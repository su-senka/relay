import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { useSearchParams } from 'react-router';
import { useMediaQuery } from '@mui/material';
import { keepPreviousData, useInfiniteQuery, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { assignmentsApi } from '../../api/clients/assignments';
import { teamsApi } from '../../api/clients/teams';
import { categoriesApi, sectionsLookupApi, tagsApi } from '../../api/clients/lookups';
import type { AssignmentListItem } from '../../api/contracts';
import { useUser } from '../../auth/useUser';
import { useToast } from '../../context/toast';
import type { ListData } from './AssignmentListScreen';
import type { FilterLookups } from './AssignmentFilters';
import { parseView, storeView, toParams, type ListView, type SortDefault } from './listView';

/**
 * A list page's view: read from the URL, written back through `update` (and remembered under the
 * page's own key), plus the inspector, which lives in the URL as `i` but is never remembered.
 *
 * The inspector has three modes by width (layout follows the room, not the device):
 * - `docked` (≥1400px and the reader chose it): a permanent 420px pane beside the list, empty until a row is picked;
 * - `overlay` (≥900px): floats over the right edge, the list does not move;
 * - `none`: the full page opens instead.
 */
export type InspectorMode = 'docked' | 'overlay' | 'none';

const dockKey = 'relay.inspector.docked';

function readDocked(): boolean {
  try {
    return window.localStorage.getItem(dockKey) === '1';
  } catch {
    return false;
  }
}

export function useListView(storageKey: string, sort?: SortDefault) {
  const [searchParams, setSearchParams] = useSearchParams();
  const view = useMemo(() => parseView(searchParams, sort), [searchParams, sort]);
  const viewKey = toParams(view, sort).toString();

  const update = useCallback(
    (patch: Partial<ListView>) => {
      const params = toParams({ ...parseView(searchParams, sort), ...patch }, sort);
      storeView(params, storageKey);
      const inspecting = searchParams.get('i');
      if (inspecting) params.set('i', inspecting);
      setSearchParams(params, { replace: true });
    },
    [searchParams, setSearchParams, sort, storageKey],
  );

  // 1400px / 900px at default text size; em so that larger text gives the list its room back.
  const canDock = useMediaQuery('(min-width:87.5em)');
  const canFloat = useMediaQuery('(min-width:56.25em)');
  const [dockedChoice, setDockedChoice] = useState(readDocked);
  const setDocked = useCallback((value: boolean) => {
    setDockedChoice(value);
    try {
      window.localStorage.setItem(dockKey, value ? '1' : '0');
    } catch {
      /* the choice just lasts until reload */
    }
  }, []);
  const inspectorMode: InspectorMode = canDock && dockedChoice ? 'docked' : canFloat ? 'overlay' : 'none';
  const inspectParam = Number(searchParams.get('i'));
  const inspectedId = inspectorMode !== 'none' && Number.isInteger(inspectParam) && inspectParam > 0 ? inspectParam : null;
  const setInspected = useCallback(
    (id: number | null) =>
      setSearchParams(
        (prev) => {
          const next = new URLSearchParams(prev);
          if (id === null) next.delete('i');
          else next.set('i', String(id));
          return next;
        },
        { replace: true },
      ),
    [setSearchParams],
  );

  return { view, viewKey, update, sort, inspectorMode, canDock, setDocked, inspectedId, setInspected };
}

export type ListViewState = ReturnType<typeof useListView>;

/** Selection as a mode: off by default; ⌘/Ctrl-click toggles, Shift-click selects a range. Resets with the view. */
export function useSelection(rowIds: number[], resetKey: string) {
  const [selectionMode, setSelectionMode] = useState(false);
  const [selected, setSelected] = useState<Set<number>>(new Set());
  const anchor = useRef<number | null>(null);

  useEffect(() => {
    setSelected(new Set());
    anchor.current = null;
  }, [resetKey]);

  const exit = useCallback(() => {
    setSelectionMode(false);
    setSelected(new Set());
    anchor.current = null;
  }, []);

  const onSelectClick = (id: number, e: { shiftKey: boolean }) => {
    setSelectionMode(true);
    setSelected((prev) => {
      const next = new Set(prev);
      if (e.shiftKey && anchor.current !== null && rowIds.includes(anchor.current) && rowIds.includes(id)) {
        const [a, b] = [rowIds.indexOf(anchor.current), rowIds.indexOf(id)].sort((x, y) => x - y);
        rowIds.slice(a, b + 1).forEach((x) => next.add(x));
      } else if (next.has(id)) next.delete(id);
      else next.add(id);
      return next;
    });
    anchor.current = id;
  };

  const toggleAll = () =>
    setSelected((prev) => (rowIds.length > 0 && rowIds.every((id) => prev.has(id)) ? new Set() : new Set(rowIds)));

  return { selectionMode, setSelectionMode, selected, onSelectClick, toggleAll, exit };
}

/** The signed-in person's pins, shared with the sidebar's "Pinned". */
export function usePins() {
  const { data: user } = useUser();
  const toast = useToast();
  const queryClient = useQueryClient();
  const pinned = useQuery({ queryKey: ['assignments', 'pinned'], queryFn: assignmentsApi.pinned, staleTime: 2 * 60_000 });
  const pinnedIds = useMemo(() => new Set(pinned.data?.map((p) => p.id)), [pinned.data]);

  const mutation = useMutation({
    mutationFn: (id: number) => (pinnedIds.has(id) ? assignmentsApi.unpin(id, user!.id!) : assignmentsApi.pin(id, user!.id!)),
    onSuccess: (_r, id) => {
      queryClient.invalidateQueries({ queryKey: ['assignments', 'pinned'] });
      toast(pinnedIds.has(id) ? 'Task unpinned.' : 'Task pinned.');
    },
    onError: () => toast.error("Couldn't change the pin."),
  });

  return {
    isPinned: (id: number) => pinnedIds.has(id),
    toggle: (id: number) => {
      if (user?.id) mutation.mutate(id);
    },
  };
}

const PAGE_SIZE = 50;

/** "Print" loads the view in one go, at most as many rows as an export holds. */
export const PRINT_MAX_ROWS = 10_000;

/**
 * One batch of a list. `taken` is how far the batch moves the paging when that is not its row
 * count: the tree of matches pages by tree, and its rows include each tree's ancestors.
 */
export interface ListPage {
  rows: AssignmentListItem[];
  total: number;
  taken?: number;
  /** The tree of matches: matching assignments, the count the page shows. */
  matchCount?: number;
}

/**
 * Continuous scroll over any paged endpoint, in batches of 50. `fetchPage` returns one batch and
 * the total; rows of every source are shaped as `AssignmentListItem` so one table shows them.
 */
export function useInfiniteList(
  queryKey: readonly unknown[],
  fetchPage: (skip: number, take: number) => Promise<ListPage>,
  enabled: boolean,
): ListData {
  const queryClient = useQueryClient();
  const query = useInfiniteQuery({
    queryKey,
    queryFn: ({ pageParam }) => fetchPage(pageParam, PAGE_SIZE),
    initialPageParam: 0,
    getNextPageParam: (last, pages) => {
      const loaded = pages.reduce((n, p) => n + (p.taken ?? p.rows.length), 0);
      return loaded < last.total && (last.taken ?? last.rows.length) > 0 ? loaded : undefined;
    },
    enabled,
    placeholderData: keepPreviousData,
  });

  const rows = useMemo(() => query.data?.pages.flatMap((p) => p.rows) ?? [], [query.data]);
  return {
    rows,
    total: query.data?.pages[0]?.total,
    matchCount: query.data?.pages[0]?.matchCount,
    isPending: query.isPending,
    isFetching: query.isFetching,
    isFetchingNextPage: query.isFetchingNextPage,
    hasNextPage: !!query.hasNextPage,
    error: query.error,
    fetchNextPage: () => void query.fetchNextPage(),
    refetch: () => void query.refetch(),
    // As few requests as the source allows instead of batch after batch; the list then holds it
    // all. A flat list comes in one; the tree of matches ends a page early on big trees.
    loadAll: async () => {
      const total = query.data?.pages[0]?.total;
      if (total === undefined || !query.hasNextPage || rows.length >= PRINT_MAX_ROWS) return;
      const pages: ListPage[] = [];
      const pageParams: number[] = [];
      let skip = 0;
      let count = 0;
      while (skip < total && count < PRINT_MAX_ROWS) {
        const page = await fetchPage(skip, Math.min(total, PRINT_MAX_ROWS) - skip);
        const taken = page.taken ?? page.rows.length;
        pages.push(page);
        pageParams.push(skip);
        if (taken === 0) break;
        skip += taken;
        count += page.rows.length;
      }
      queryClient.setQueryData(queryKey, { pages, pageParams });
    },
  };
}

/** Category, section, tag and team names for Filters and its tokens. */
export function useLookups(departmentId: number | undefined): FilterLookups {
  const categories = useQuery({
    queryKey: ['categories', departmentId],
    queryFn: () => categoriesApi.forDepartment(departmentId!),
    enabled: departmentId !== undefined,
    staleTime: 5 * 60_000,
  });
  const sections = useQuery({
    queryKey: ['sections', departmentId],
    queryFn: () => sectionsLookupApi.forDepartment(departmentId!),
    enabled: departmentId !== undefined,
    staleTime: 5 * 60_000,
  });
  const tags = useQuery({ queryKey: ['tags'], queryFn: tagsApi.all, staleTime: 5 * 60_000 });
  const teams = useQuery({
    queryKey: ['teams', 'department', departmentId],
    queryFn: () => teamsApi.forDepartment(departmentId!),
    enabled: departmentId !== undefined,
    staleTime: 60_000,
  });

  return useMemo(
    () => ({
      categories: (categories.data ?? []).map((x) => ({ id: x.id, name: x.name })),
      sections: (sections.data ?? []).map((x) => ({ id: x.id, name: x.name })),
      tags: (tags.data ?? []).map((x) => ({ id: x.id, name: x.name })),
      teams: (teams.data ?? []).map((x) => ({ id: x.id, name: x.name })),
    }),
    [categories.data, sections.data, tags.data, teams.data],
  );
}
