import { useCallback, useMemo, useState } from 'react';
import { useIsFetching, useQueryClient, type QueryClient } from '@tanstack/react-query';
import { assignmentsApi } from '../../api/clients/assignments';
import type { AssignmentListItem, AssignmentTreeRow } from '../../api/contracts';
import { LONG_LIST_AFTER } from '../../lib/longList';

/** A parent's children, as the table loads them on expand; "Expand a level" fills the same cache. */
export const subordinatesKey = (id: number) => ['assignments', 'subordinates', id] as const;

/** "Expand a level" asks for at most this many parents per request, and asks first above it. */
export const EXPAND_LEVEL_BATCH = 500;

/**
 * A child loaded on expand that the search did not bring: shown muted, like any other context row.
 * With `plain` nothing was searched, so the child is shown as it is.
 */
const asContext = (row: AssignmentListItem, depth: number, plain: boolean): AssignmentTreeRow => ({
  ...row,
  depth,
  matches: plain,
  hidden: false,
  matchedInDescription: false,
  matchedInAttachment: false,
});

/**
 * The rows of the tree of matches and what is open in it. Each match's
 * path is open from the start and shows only the way to the matches; a node opened by hand (or by
 * "Expand a level") shows every child, those the search did not bring muted.
 */
export interface TreeResults {
  /** The rows the server sent, by parent. */
  resultChildren: Map<number, AssignmentTreeRow[]>;
  byId: Map<number, AssignmentTreeRow>;
  roots: AssignmentTreeRow[];
  expanded: Set<number>;
  /** Open with every child, not only the path to the matches. */
  full: Set<number>;
  setOpen: (id: number, open: boolean) => void;
  /** The children shown under an open node: every child once loaded for a full node, else the path. */
  childrenOf: (parent: AssignmentTreeRow, loaded: AssignmentListItem[] | undefined) => AssignmentTreeRow[];
  /**
   * The children go in their own scrolling box, not into the tree: only in a plain tree, past
   * LONG_LIST_AFTER (the long-list rule). The tree of matches keeps them inline, each with its look.
   */
  boxed: (loaded: AssignmentListItem[] | undefined) => boolean;
}

interface Overrides {
  key: string;
  opened: Set<number>;
  closed: Set<number>;
  full: Set<number>;
}

const fresh = (key: string): Overrides => ({ key, opened: new Set(), closed: new Set(), full: new Set() });

export function useTreeResults(
  rows: AssignmentTreeRow[],
  resetKey: string,
  departmentId: number | null,
  options?: { plain?: boolean },
) {
  const plain = options?.plain ?? false;
  const queryClient = useQueryClient();
  const [state, setState] = useState<Overrides>(() => fresh(resetKey));
  // A new view starts from its own matches, not from what was open in the last one.
  const overrides = state.key === resetKey ? state : fresh(resetKey);
  if (state !== overrides) setState(overrides);
  // The level buttons read what is on screen from the cache: re-read when the children of a node
  // open in full arrive. Only those: the inspector loads the children of whatever it shows, and
  // redrawing the whole list for that made opening a row slow.
  useIsFetching({
    predicate: (q) => q.queryKey[0] === 'assignments' && q.queryKey[1] === 'subordinates' && overrides.full.has(q.queryKey[2] as number),
  });

  const { resultChildren, byId, roots, seeded } = useMemo(() => {
    const byId = new Map(rows.map((r) => [r.id, r]));
    const resultChildren = new Map<number, AssignmentTreeRow[]>();
    const roots: AssignmentTreeRow[] = [];
    for (const row of rows) {
      if (row.parentId !== null && byId.has(row.parentId)) {
        const siblings = resultChildren.get(row.parentId) ?? [];
        siblings.push(row);
        resultChildren.set(row.parentId, siblings);
      } else roots.push(row);
    }
    return { resultChildren, byId, roots, seeded: new Set(resultChildren.keys()) };
  }, [rows]);

  const expanded = useMemo(() => {
    const open = new Set([...seeded, ...overrides.opened]);
    overrides.closed.forEach((id) => open.delete(id));
    return open;
  }, [seeded, overrides]);

  const childrenOf = useCallback(
    (parent: AssignmentTreeRow, loaded: AssignmentListItem[] | undefined) => {
      const path = resultChildren.get(parent.id) ?? [];
      if (!overrides.full.has(parent.id) || !loaded) return path;
      return loaded.map((child) => byId.get(child.id) ?? asContext(child, parent.depth + 1, plain));
    },
    [resultChildren, byId, overrides.full, plain],
  );

  const boxed = useCallback(
    (loaded: AssignmentListItem[] | undefined) => plain && (loaded?.length ?? 0) > LONG_LIST_AFTER,
    [plain],
  );

  const update = useCallback(
    (change: (o: Overrides) => Overrides) => setState((prev) => change(prev.key === resetKey ? prev : fresh(resetKey))),
    [resetKey],
  );

  const setOpen = useCallback(
    (id: number, open: boolean) =>
      update((o) => {
        const opened = new Set(o.opened);
        const closed = new Set(o.closed);
        const full = new Set(o.full);
        if (open) {
          opened.add(id);
          closed.delete(id);
          full.add(id);
        } else {
          opened.delete(id);
          closed.add(id);
        }
        return { ...o, opened, closed, full };
      }),
    [update],
  );

  // The same object until the tree itself changes: the table's rows skip a redraw while it holds.
  const tree: TreeResults = useMemo(
    () => ({ resultChildren, byId, roots, expanded, full: overrides.full, setOpen, childrenOf, boxed }),
    [resultChildren, byId, roots, expanded, overrides.full, setOpen, childrenOf, boxed],
  );

  /** Every row now on screen, with its depth, in order. */
  const visible = () => {
    const out: AssignmentTreeRow[] = [];
    const walk = (row: AssignmentTreeRow) => {
      out.push(row);
      if (!expanded.has(row.id)) return;
      const loaded = queryClient.getQueryData<AssignmentListItem[]>(subordinatesKey(row.id));
      // A boxed list is its own table: the level buttons stop at it.
      if (boxed(loaded)) return;
      childrenOf(row, loaded).forEach(walk);
    };
    roots.forEach(walk);
    return out;
  };

  const shown = visible();
  const openShown = shown.filter((r) => expanded.has(r.id));
  const closedShown = shown.filter((r) => r.hasChildren && !r.hidden && !expanded.has(r.id));

  /** "Collapse a level": the deepest open level closes. */
  const collapseLevel = () => {
    const deepest = Math.max(...openShown.map((r) => r.depth));
    const ids = openShown.filter((r) => r.depth === deepest).map((r) => r.id);
    update((o) => {
      const opened = new Set(o.opened);
      const closed = new Set(o.closed);
      ids.forEach((id) => {
        opened.delete(id);
        closed.add(id);
      });
      return { ...o, opened, closed };
    });
  };

  const [expanding, setExpanding] = useState(false);
  /** Above the batch size, "Expand a level" asks first: this many to open. */
  const [confirmCount, setConfirmCount] = useState<number | null>(null);

  const openAll = async (ids: number[]) => {
    setConfirmCount(null);
    setExpanding(true);
    try {
      await loadChildren(queryClient, ids.filter((id) => !queryClient.getQueryData(subordinatesKey(id))), departmentId);
      update((o) => ({
        ...o,
        opened: new Set([...o.opened, ...ids]),
        closed: new Set([...o.closed].filter((id) => !ids.includes(id))),
        full: new Set([...o.full, ...ids]),
      }));
    } finally {
      setExpanding(false);
    }
  };

  /** "Expand a level": every closed node on screen opens with all its children. */
  const expandLevel = () => {
    const ids = closedShown.map((r) => r.id);
    if (ids.length > EXPAND_LEVEL_BATCH) setConfirmCount(ids.length);
    else return openAll(ids);
  };

  return {
    tree,
    canCollapse: openShown.length > 0,
    canExpand: closedShown.length > 0 && !expanding,
    expanding,
    collapseLevel,
    expandLevel,
    confirmCount,
    confirmExpand: () => openAll(closedShown.map((r) => r.id)),
    cancelExpand: () => setConfirmCount(null),
  };
}

export type TreeResultsState = ReturnType<typeof useTreeResults>;

/** One request per 500 parents; each parent's children go where its own expand would put them. */
async function loadChildren(queryClient: QueryClient, ids: number[], departmentId: number | null) {
  for (let i = 0; i < ids.length; i += EXPAND_LEVEL_BATCH) {
    const batch = ids.slice(i, i + EXPAND_LEVEL_BATCH);
    const children = await assignmentsApi.childrenOf(batch, departmentId);
    const byParent = new Map<number, AssignmentListItem[]>(batch.map((id) => [id, []]));
    children.forEach((c) => c.parentId !== null && byParent.get(c.parentId)?.push(c));
    byParent.forEach((list, id) => queryClient.setQueryData(subordinatesKey(id), list));
  }
}
