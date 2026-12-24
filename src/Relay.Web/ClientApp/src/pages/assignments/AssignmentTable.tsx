import { LongListBox } from '../../components/LongListBox';
import { AddLinkDialog, LinkMark, type LinkSource } from '../../components/AssignmentLinks';
import { PersonHover } from '../../components/PersonHover';
import { StatusDot } from '../../components/StatusDot';
import { LONG_LIST_AFTER } from '../../lib/longList';
import {
  Fragment,
  memo,
  useCallback,
  useLayoutEffect,
  useMemo,
  useRef,
  useState,
  useSyncExternalStore,
  type KeyboardEvent,
  type MouseEvent,
  type PointerEvent,
  type ReactNode,
} from 'react';
import { Link } from 'react-router';
import ChevronRightRoundedIcon from '@mui/icons-material/ChevronRightRounded';
import LockOutlinedIcon from '@mui/icons-material/LockOutlined';
import MoreHorizRoundedIcon from '@mui/icons-material/MoreHorizRounded';
import {
  Box,
  Checkbox,
  IconButton,
  Menu,
  MenuItem,
  Skeleton,
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableRow,
  TableSortLabel,
  Typography,
} from '@mui/material';
import { useQuery } from '@tanstack/react-query';
import { assignmentsApi } from '../../api/clients/assignments';
import { AssignmentState, ListAssignmentsSortField } from '../../api/contracts';
import type { AssignmentListItem, AssignmentTreeRow } from '../../api/contracts';
import { useToast } from '../../context/toast';
import { useViewportFill } from '../../hooks/useViewportFill';
import { deadlineColor, deadlineText, markTone, deadlineNote } from '../../lib/deadline';
import { assignmentStateLabel, formatAssignmentCode } from '../../lib/format';
import { visuallyHidden } from '../../lib/a11y';
import { matchRanges } from '../../lib/highlight';
import { canCreateSubtask, hierarchyPath, newSubtaskPath } from '../../lib/assignmentActions';
import { tableHeadFill } from '../../theme/components';
import { subordinatesKey, type TreeResults } from './treeResults';

/**
 * Columns that give way on narrow screens; the name cell then carries number and deadline. Paper
 * keeps them all: a print media query sees the printer's default paper (portrait), not the A4
 * landscape page the list asks for.
 */
const hideBelow = {
  sm: { display: { xs: 'none', sm: 'table-cell' }, '@media print': { display: 'table-cell' } },
  md: { display: { xs: 'none', md: 'table-cell' }, '@media print': { display: 'table-cell' } },
} as const;

/**
 * Fixed column widths (rem, so they grow with the text size). With `table-layout: fixed` nothing is
 * re-measured when "Load more" appends rows. Name takes
 * what is left, at least `name`; below that the table scrolls sideways inside its card.
 */
const col = { select: 3, code: 8, name: 14, sections: 11, state: 8.5, solver: 11, due: 9.5, percent: 7.5, actions: 2.75 };

type ResizableKey = 'code' | 'sections' | 'state' | 'solver' | 'due' | 'percent';

/** How far a column may be dragged (rem), and what an arrow key moves it by. */
const MIN_COL = 4;
const MAX_COL = 40;
const COL_STEP = 0.5;
const clampCol = (rem: number) => Math.min(MAX_COL, Math.max(MIN_COL, rem));

/** One line, cut with "…" when the fixed width is too narrow. */
const oneLine = { whiteSpace: 'nowrap', overflow: 'hidden', textOverflow: 'ellipsis' } as const;

/** The solver and progress columns while the inspector takes the width. */
const hiddenColumn = { display: 'none' } as const;

/** The box the table is laid out in: the columns below give way by its width, not the window's. */
const tableContainer = { '@media screen': { containerType: 'inline-size', containerName: 'relay-table' } } as const;

/** Hidden while the table's box is narrower than `rem` (on screen; paper keeps every column). */
const hiddenUnder = (rem: number | null) => (rem === null ? {} : { [`@container relay-table (max-width: ${rem - 0.01}rem)`]: hiddenColumn });

/**
 * What a click changes: the selection, the row holding focus, the row in the inspector. Each row
 * subscribes to its own part of it (`useRowState`), so a click redraws the rows it changes and
 * not the hundreds of rows of a broad search.
 */
interface RowState {
  selected: Set<number>;
  activeId: number | null;
  inspectedId: number | null;
}

function createRowStateStore(initial: RowState) {
  let state = initial;
  const listeners = new Set<() => void>();
  return {
    get: () => state,
    set: (next: RowState) => {
      if (next.selected === state.selected && next.activeId === state.activeId && next.inspectedId === state.inspectedId) return;
      state = next;
      listeners.forEach((listener) => listener());
    },
    subscribe: (listener: () => void) => {
      listeners.add(listener);
      return () => {
        listeners.delete(listener);
      };
    },
  };
}

type RowStateStore = ReturnType<typeof createRowStateStore>;

/** `pick` returns a flag or a stored value, never a new object, or the row redraws every time. */
const useRowState = <T,>(store: RowStateStore, pick: (state: RowState) => T) =>
  useSyncExternalStore(store.subscribe, () => pick(store.get()));

/** Marks the box that scrolls the rows, so the load-more observer can watch that box. */
export const TABLE_SCROLL_ATTR = 'data-table-scroll';

export interface TableActions {
  /** Plain click / Enter: open the assignment (the inspector, once it exists). */
  onOpen: (id: number) => void;
  /** ⌘/Ctrl+Enter: the full page. */
  onOpenFull: (id: number) => void;
  /** A click with modifiers, or any click while selecting. */
  onSelectClick: (id: number, event: { shiftKey: boolean; metaKey: boolean; ctrlKey: boolean }) => void;
  isPinned: (id: number) => boolean;
  onTogglePin: (id: number) => void;
  /** A row took keyboard focus: with the inspector open, ↑↓ walk through assignments like Mail. */
  onRowFocus?: (id: number) => void;
}

interface Sort {
  sortBy: ListAssignmentsSortField;
  sortDescending: boolean;
  onSort: (field: ListAssignmentsSortField) => void;
}

/**
 * The Assignments list. Rows are keyboard-navigable (↑↓, Enter, ⌘/Ctrl+Enter, → / ← to expand,
 * Space to select), the name is a real link (⌘-click opens a new tab), and a right-click or the ⋯
 * button opens the row menu. Children load on expand and sit indented under their parent.
 *
 * With `tree`, the rows are the tree of matches: `rows` are its tops,
 * the path to each match is open, rows the search did not bring are muted, and the search is
 * marked in names and numbers.
 */
export function AssignmentTable({
  rows,
  flat,
  showSections = false,
  showState = true,
  sort,
  selectionMode,
  selected,
  onToggleAll,
  actions,
  footer,
  inspectedId = null,
  compact = false,
  scrollAfter,
  scrollLabel = 'Sub-tasks',
  fillViewport = false,
  fillRemaining = false,
  tree,
}: {
  rows: AssignmentListItem[];
  /** Every level in one list (search results, personal, late): no expanders, parent path shown. */
  flat: boolean;
  /** Late assignments are read per section. */
  showSections?: boolean;
  /** Off where every row has the same state (Overdue tasks): the deadline already says it. */
  showState?: boolean;
  /** Omit for a list the server orders itself (a parent's children): plain headers. */
  sort?: Sort;
  selectionMode: boolean;
  selected: Set<number>;
  onToggleAll: () => void;
  actions: TableActions;
  footer?: ReactNode;
  /** The row shown in the inspector: marked as current. */
  inspectedId?: number | null;
  /** The inspector takes width: drop the solver and progress columns. */
  compact?: boolean;
  /** A parent's children: past this many rows the table scrolls in a box of its own. */
  scrollAfter?: number;
  /** Names the scroll box; when given, the box also shows the count (no heading above says it). */
  scrollLabel?: string;
  /**
   * A list page: the card scrolls the rows itself and ends where the window ends, so the page does
   * not scroll; the header sticks to the card while the table also scrolls sideways (a sideways
   * scroller cannot stick to the page). Without the room for that, the card is at most a screen tall.
   */
  fillViewport?: boolean;
  /** With `scrollAfter`: the long-list box grows to the bottom of the screen (the detail page). */
  fillRemaining?: boolean;
  /** The tree of matches: what is open lives with the list page, which also has the level buttons. */
  tree?: { results: TreeResults; search: string };
}) {
  const wide = compact ? hiddenColumn : hideBelow.md;
  const [expanded, setExpanded] = useState<Set<number>>(new Set());
  const [activeId, setActiveId] = useState<number | null>(null);
  const [linking, setLinking] = useState<LinkSource | null>(null);
  const [menu, setMenu] = useState<{ row: AssignmentListItem; anchor: HTMLElement | null; position?: { top: number; left: number } } | null>(null);

  const setLocalOpen = useCallback(
    (id: number, open: boolean) =>
      setExpanded((prev) => {
        const next = new Set(prev);
        if (open) next.add(id);
        else next.delete(id);
        return next;
      }),
    [],
  );
  const setOpen = tree ? tree.results.setOpen : setLocalOpen;

  // A placeholder takes no focus: the first real row does.
  const treeById = tree?.results.byId;
  const firstId = useMemo(
    () => (treeById ? [...treeById.values()].find((r) => !r.hidden)?.id : rows[0]?.id) ?? null,
    [treeById, rows],
  );
  const [rowState] = useState(() => createRowStateStore({ selected, activeId: activeId ?? firstId, inspectedId }));
  useLayoutEffect(() => rowState.set({ selected, activeId: activeId ?? firstId, inspectedId }));

  // The page hands in new handlers on every render; the rows keep these, which call the latest.
  const latestActions = useRef(actions);
  useLayoutEffect(() => {
    latestActions.current = actions;
  });
  const rowActions = useMemo<TableActions>(
    () => ({
      onOpen: (id) => latestActions.current.onOpen(id),
      onOpenFull: (id) => latestActions.current.onOpenFull(id),
      onSelectClick: (id, event) => latestActions.current.onSelectClick(id, event),
      isPinned: (id) => latestActions.current.isPinned(id),
      onTogglePin: (id) => latestActions.current.onTogglePin(id),
      onRowFocus: (id) => latestActions.current.onRowFocus?.(id),
    }),
    [],
  );
  const openMenu = useCallback<RowContext['openMenu']>((row, anchor, position) => setMenu({ row, anchor, position }), []);

  const onKeyDown = (e: KeyboardEvent<HTMLTableSectionElement>) => {
    const rowEl = (e.target as HTMLElement).closest<HTMLTableRowElement>('tr[data-row-id]');
    if (!rowEl || e.target !== rowEl) return;
    const id = Number(rowEl.dataset.rowId);
    const all = [...e.currentTarget.querySelectorAll<HTMLTableRowElement>('tr[data-row-id]')];
    const index = all.indexOf(rowEl);

    const handlers: Record<string, () => void> = {
      ArrowDown: () => all[index + 1]?.focus(),
      ArrowUp: () => all[index - 1]?.focus(),
      Home: () => all[0]?.focus(),
      End: () => all[all.length - 1]?.focus(),
      Enter: () => (e.metaKey || e.ctrlKey ? actions.onOpenFull(id) : selectionMode ? actions.onSelectClick(id, e) : actions.onOpen(id)),
      ' ': () => actions.onSelectClick(id, { shiftKey: e.shiftKey, metaKey: true, ctrlKey: false }),
      ArrowRight: () => rowEl.dataset.hasChildren === 'true' && setOpen(id, true),
      ArrowLeft: () => setOpen(id, false),
    };
    const handler = handlers[e.key];
    if (handler) {
      e.preventDefault();
      handler();
    }
  };

  // Dragged widths: only in this table's state, so leaving the page resets
  // them. `eff` is what every width and give-way threshold below reads.
  const [widths, setWidths] = useState<Partial<Record<ResizableKey, number>>>({});
  const eff = { ...col, ...widths };
  const setWidth = useCallback(
    (key: ResizableKey, rem: number | null) =>
      setWidths((prev) => {
        if (rem === null) {
          if (!(key in prev)) return prev;
          const rest = { ...prev };
          delete rest[key];
          return rest;
        }
        return prev[key] === rem ? prev : { ...prev, [key]: rem };
      }),
    [],
  );
  const resizer = (key: ResizableKey, label: string) => (
    <ColumnResizer label={label} value={eff[key]} onChange={(rem) => setWidth(key, rem)} />
  );

  // The narrowest the table may get at each width: the fixed columns shown there plus Name.
  const sel = selectionMode ? col.select : 0;
  const atXs = sel + col.name + col.actions;
  const atSm = atXs + eff.code + (showState ? eff.state : 0) + eff.due;
  // From md every column shows while the box holds them all. Beside the sidebar it often does not
  // (an iPad held sideways left the table 1261px wide in an 880px card, Completed and the menu off
  // to the side), so they give way one at a time as the box narrows: section first, then Completed,
  // then Solver; the detail shows them all. Below that the box scrolls sideways.
  let fits = atSm + (showSections ? eff.sections : 0) + (compact ? 0 : eff.solver + eff.percent);
  const giveWay = (shown: boolean, width: number) => {
    if (!shown) return null;
    const under = fits;
    fits -= width;
    return under;
  };
  const sectionsUnder = giveWay(showSections, eff.sections);
  const percentUnder = giveWay(!compact, eff.percent);
  const solverUnder = giveWay(!compact, eff.solver);
  const minWidth = { xs: `${atXs}rem`, sm: `${atSm}rem` };
  const w = (rem: number) => ({ width: `${rem}rem` });
  const cols = useMemo(
    () => ({
      sections: { ...hideBelow.md, ...hiddenUnder(sectionsUnder) },
      solver: { ...wide, ...hiddenUnder(solverUnder) },
      percent: { ...wide, ...hiddenUnder(percentUnder) },
    }),
    [wide, sectionsUnder, solverUnder, percentUnder],
  );

  // How many columns the header shows: the window's breakpoints, the box's width and `compact` hide
  // some. A cell spanning the row (a long list of sub-tasks) spans these; counting the hidden ones
  // too made the table add them back as empty columns that took half the width from Name.
  const headRow = useRef<HTMLTableRowElement>(null);
  const [shownColumns, setShownColumns] = useState<number | null>(null);
  useLayoutEffect(() => {
    const head = headRow.current;
    if (!head) return;
    const count = () => setShownColumns([...head.cells].filter((cell) => getComputedStyle(cell).display !== 'none').length);
    count();
    // Columns give way as the table narrows, so its header row resizes whenever the count may change.
    const observer = typeof ResizeObserver !== 'undefined' ? new ResizeObserver(count) : null;
    observer?.observe(head);
    // Paper shows every column.
    const print = window.matchMedia?.('print');
    print?.addEventListener('change', count);
    return () => {
      observer?.disconnect();
      print?.removeEventListener('change', count);
    };
  }, [selectionMode, showSections, showState, compact]);

  // The same object from click to click: what a click changes reaches the rows through `rowState`.
  const treeResults = tree?.results;
  const treeSearch = tree?.search;
  const rowProps = useMemo<RowContext>(
    () => ({
      searching: flat,
      showSections,
      showState,
      selectionMode,
      expanded: treeResults ? treeResults.expanded : expanded,
      tree: treeResults ? { results: treeResults, search: treeSearch ?? '' } : undefined,
      rowState,
      setActiveId,
      setOpen,
      actions: rowActions,
      openMenu,
      cols,
      shownColumns,
    }),
    [flat, showSections, showState, selectionMode, treeResults, treeSearch, expanded, rowState, setOpen, rowActions, openMenu, cols, shownColumns],
  );

  const loadedIds = rows.map((r) => r.id);
  const allSelected = loadedIds.length > 0 && loadedIds.every((id) => selected.has(id));

  const boxed = scrollAfter !== undefined && rows.length > scrollAfter;
  const fill = useViewportFill<HTMLDivElement>(fillViewport && !boxed);

  const table = (
    <Box sx={tableContainer}>
      <Table aria-label="Tasks" sx={{ tableLayout: 'fixed', minWidth }}>
        <TableHead>
          <TableRow
            ref={headRow}
            sx={{
              // Sticks to the top of the box that scrolls the rows. Opaque, in the head's own tint.
              '& th': {
                position: 'sticky',
                top: 0,
                zIndex: 2,
                bgcolor: 'background.paper',
                backgroundImage: (t) => `linear-gradient(${tableHeadFill(t)}, ${tableHeadFill(t)})`,
              },
            }}
          >
            {selectionMode && (
              <TableCell padding="checkbox" className="no-print" sx={w(col.select)}>
                <Checkbox
                  size="small"
                  checked={allSelected}
                  indeterminate={!allSelected && loadedIds.some((id) => selected.has(id))}
                  onChange={onToggleAll}
                  slotProps={{ input: { 'aria-label': 'Select all loaded' } }}
                />
              </TableCell>
            )}
            <SortCell field={ListAssignmentsSortField.Code} label="Number" sort={sort} sx={{ ...hideBelow.sm, ...w(eff.code) }} resizer={resizer('code', 'Number')} />
            <SortCell field={ListAssignmentsSortField.Name} label="Name" sort={sort} />
            {showSections && <TableCell aria-label="Section" sx={{ ...cols.sections, ...w(eff.sections), ...resizable }}>
                Section
                {resizer('sections', 'Section')}
              </TableCell>}
            {showState && <SortCell field={ListAssignmentsSortField.State} label="State" sort={sort} sx={{ ...hideBelow.sm, ...w(eff.state) }} resizer={resizer('state', 'State')} />}
            <TableCell aria-label="Solver" sx={{ ...cols.solver, ...w(eff.solver), ...resizable }}>
              Solver
              {resizer('solver', 'Solver')}
            </TableCell>
            <SortCell field={ListAssignmentsSortField.DateOfExpectedCompletion} label="Deadline" sort={sort} sx={{ ...hideBelow.sm, ...w(eff.due) }} resizer={resizer('due', 'Deadline')} />
            <SortCell field={ListAssignmentsSortField.PercentFinished} label="Progress" sort={sort} sx={{ ...cols.percent, ...w(eff.percent) }} align="right" resizer={resizer('percent', 'Progress')} />
            <TableCell sx={w(col.actions)}>
              <Box component="span" sx={visuallyHidden}>
                Actions
              </Box>
            </TableCell>
          </TableRow>
        </TableHead>
        <TableBody onKeyDown={onKeyDown}>
          {rows.map((row) => (
            <AssignmentRow key={row.id} row={row} depth={tree ? (row as AssignmentTreeRow).depth : 0} ctx={rowProps} />
          ))}
        </TableBody>
      </Table>
    </Box>
  );

  return (
    <>
      {boxed ? (
        <LongListBox count={rows.length} label={scrollLabel} showCount={scrollLabel !== 'Sub-tasks'} fillRemaining={fillRemaining}>
          {table}
          {footer}
        </LongListBox>
      ) : (
        // The rows never spill out of the card: too wide, and the box scrolls sideways.
        <Box
          ref={fill.ref}
          {...{ [TABLE_SCROLL_ATTR]: 'true' }}
          sx={{
            overflow: 'auto',
            // A list page's box is the whole card: round it like the card so the header tint fits.
            ...(fillViewport && {
              maxHeight: fill.room !== null ? `${fill.room}px` : 'calc(100dvh - 56px)',
              borderRadius: (t) => `${t.app.radius.card}px`,
            }),
          }}
        >
          {table}
          {footer}
        </Box>
      )}

      <RowMenu menu={menu} onClose={() => setMenu(null)} actions={actions} onAddLink={setLinking} />
      <AddLinkDialog assignment={linking} onClose={() => setLinking(null)} />
    </>
  );
}


function SortCell({
  field,
  label,
  sort,
  sx,
  align,
  resizer,
}: {
  field: ListAssignmentsSortField;
  label: string;
  sort?: Sort;
  sx?: object;
  align?: 'right';
  resizer?: ReactNode;
}) {
  // The header is named by its label alone: from its content it would read "Deadline Column width Deadline".
  const name = resizer ? label : undefined;
  const cellSx = resizer ? { ...sx, ...resizable } : sx;
  if (!sort)
    return (
      <TableCell align={align} aria-label={name} sx={cellSx}>
        {label}
        {resizer}
      </TableCell>
    );
  const active = sort.sortBy === field;
  return (
    <TableCell align={align} aria-label={name} sortDirection={active ? (sort.sortDescending ? 'desc' : 'asc') : false} sx={cellSx}>
      <TableSortLabel active={active} direction={active && sort.sortDescending ? 'desc' : 'asc'} onClick={() => sort.onSort(field)}>
        {label}
      </TableSortLabel>
      {resizer}
    </TableCell>
  );
}

/**
 * Shows the drag handle while the header cell is hovered or holds focus. The sticky header cell is
 * already a containing block, so the handle needs no `position: relative` (and setting it here
 * would lose to the row's `& th { position: sticky }` anyway).
 */
const resizable = {
  '&:hover .col-resizer, &:focus-within .col-resizer': { opacity: 1 },
} as const;

/**
 * The drag handle at a header cell's right edge: drag, ←/→ for 0.5 rem,
 * double-click to go back to the default. It never sorts: the pointer and click events stop here.
 */
function ColumnResizer({ label, value, onChange }: { label: string; value: number; onChange: (rem: number | null) => void }) {
  const drag = useRef<{ x: number; width: number } | null>(null);
  const rootRem = () => parseFloat(getComputedStyle(document.documentElement).fontSize) || 16;
  return (
    <Box
      className="col-resizer no-print"
      role="separator"
      aria-orientation="vertical"
      aria-label={`Column width ${label}`}
      aria-valuenow={value}
      aria-valuemin={MIN_COL}
      aria-valuemax={MAX_COL}
      tabIndex={0}
      onClick={(e) => e.stopPropagation()}
      onDoubleClick={(e) => {
        e.stopPropagation();
        onChange(null);
      }}
      onPointerDown={(e: PointerEvent<HTMLElement>) => {
        e.stopPropagation();
        drag.current = { x: e.clientX, width: value };
        e.currentTarget.setPointerCapture?.(e.pointerId);
      }}
      onPointerMove={(e: PointerEvent<HTMLElement>) => {
        if (!drag.current) return;
        onChange(clampCol(drag.current.width + (e.clientX - drag.current.x) / rootRem()));
      }}
      onPointerUp={(e: PointerEvent<HTMLElement>) => {
        drag.current = null;
        e.currentTarget.releasePointerCapture?.(e.pointerId);
      }}
      onPointerCancel={() => {
        drag.current = null;
      }}
      onKeyDown={(e: KeyboardEvent<HTMLElement>) => {
        const step = e.key === 'ArrowRight' ? COL_STEP : e.key === 'ArrowLeft' ? -COL_STEP : 0;
        if (!step) return;
        e.preventDefault();
        e.stopPropagation();
        onChange(clampCol(value + step));
      }}
      sx={{
        position: 'absolute',
        top: 0,
        bottom: 0,
        right: 0,
        width: 8,
        cursor: 'col-resize',
        touchAction: 'none',
        opacity: 0,
        '&:focus-visible': { opacity: 1 },
        // The line sits in the strip's right 2px, on the column border.
        '&::after': { content: '""', position: 'absolute', top: 0, bottom: 0, right: 0, width: 2, bgcolor: 'divider' },
      }}
    />
  );
}

interface RowContext {
  searching: boolean;
  showSections: boolean;
  showState: boolean;
  selectionMode: boolean;
  expanded: Set<number>;
  tree?: { results: TreeResults; search: string };
  /** Selection, focus and the inspected row: each row reads its own part. */
  rowState: RowStateStore;
  setActiveId: (id: number) => void;
  setOpen: (id: number, open: boolean) => void;
  actions: TableActions;
  openMenu: (row: AssignmentListItem, anchor: HTMLElement | null, position?: { top: number; left: number }) => void;
  /** Each giving-way column's display rules (the window's breakpoints and the box's width). */
  cols: { sections: object; solver: object; percent: object };
  /** The columns the header shows, once measured. */
  shownColumns: number | null;
}

const isOverdue = (row: AssignmentListItem) => deadlineText(row.dateOfExpectedCompletion, row.state).overdue;

function StateCell({ row }: { row: AssignmentListItem }) {
  const deadline = deadlineText(row.dateOfExpectedCompletion, row.state);
  const label = deadline.overdue ? 'Overdue' : assignmentStateLabel(row);
  return (
    // One line, like every cell: the longest state ("Canceled with parent task", 9c) is cut with
    // "…", the whole of it on hover and on the detail (wrapped, it made the row two lines tall).
    <Box title={label} sx={{ display: 'flex', alignItems: 'center', gap: 0.75, minWidth: 0 }}>
      <StatusDot tone={markTone(row.state, deadline)} />
      <Typography variant="body2" sx={{ ...oneLine, minWidth: 0 }}>
        {label}
      </Typography>
    </Box>
  );
}

function Meter({ value }: { value: number }) {
  const pct = Math.max(0, Math.min(100, value));
  return (
    <Box sx={{ display: 'flex', alignItems: 'center', gap: 1, justifyContent: 'flex-end' }}>
      <Box
        role="meter"
        aria-valuenow={pct}
        aria-valuemin={0}
        aria-valuemax={100}
        aria-label="Progress"
        sx={{ width: 48, height: 4, borderRadius: 2, bgcolor: 'action.hover', overflow: 'hidden' }}
      >
        <Box sx={{ width: `${pct}%`, height: '100%', bgcolor: 'text.secondary', borderRadius: 2 }} />
      </Box>
      <Typography variant="body2" sx={{ minWidth: 28, textAlign: 'right', fontVariantNumeric: 'tabular-nums' }}>
        {pct}
      </Typography>
    </Box>
  );
}

/** The search marked in a name or number; elsewhere the text as it is. */
function Marked({ text, term, ignoreSpaces = false }: { text: string; term: string | undefined; ignoreSpaces?: boolean }) {
  const ranges = term ? matchRanges(text, term, ignoreSpaces) : [];
  if (ranges.length === 0) return <>{text}</>;
  const parts: ReactNode[] = [];
  let at = 0;
  ranges.forEach(([start, end], i) => {
    parts.push(text.slice(at, start));
    parts.push(
      <Box key={i} component="mark" sx={{ bgcolor: 'action.selected', color: 'inherit', fontWeight: 600, borderRadius: '2px' }}>
        {text.slice(start, end)}
      </Box>,
    );
    at = end;
  });
  parts.push(text.slice(at));
  return <>{parts}</>;
}

/**
 * A row with nothing to show per column (an ancestor the reader may not open, sub-tasks still
 * loading): its say in Name, and empty cells that hide exactly as the header's do. One cell
 * spanning every column, hidden ones included, made the table add those back as empty columns on
 * the right, which took half the width from Name.
 */
function PlainRow({ ctx, children, hidden = false }: { ctx: RowContext; children: ReactNode; hidden?: boolean }) {
  return (
    <TableRow aria-hidden={hidden || undefined}>
      {ctx.selectionMode && <TableCell padding="checkbox" className="no-print" />}
      <TableCell sx={hideBelow.sm} />
      <TableCell>{children}</TableCell>
      {ctx.showSections && <TableCell sx={ctx.cols.sections} />}
      {ctx.showState && <TableCell sx={hideBelow.sm} />}
      <TableCell sx={ctx.cols.solver} />
      <TableCell sx={hideBelow.sm} />
      <TableCell sx={ctx.cols.percent} />
      <TableCell />
    </TableRow>
  );
}

/** Sub-tasks on their way: one placeholder line where their names will be. */
function LoadingRow({ ctx, depth }: { ctx: RowContext; depth: number }) {
  return (
    <PlainRow ctx={ctx} hidden>
      <Box sx={{ display: 'flex', alignItems: 'center', gap: 0.5, pl: depth * 2.5 }}>
        <Box sx={{ width: 28, flexShrink: 0 }} />
        <Skeleton variant="text" sx={{ flex: '0 1 60%' }} />
      </Box>
    </PlainRow>
  );
}

/** An ancestor the reader may not open: it keeps the tree whole and says nothing about itself. */
function HiddenRow({ row, ctx }: { row: AssignmentTreeRow; ctx: RowContext }) {
  return (
    <Fragment>
      <PlainRow ctx={ctx}>
        <Box sx={{ display: 'flex', alignItems: 'center', gap: 0.5, pl: row.depth * 2.5 }}>
          <Box sx={{ width: 28, flexShrink: 0 }} />
          <Typography variant="body2" sx={{
            color: 'text.secondary'
          }}>
            Task you don't have access to
          </Typography>
        </Box>
      </PlainRow>
      {ctx.tree && <TreeChildRows parent={row} ctx={ctx} />}
    </Fragment>
  );
}

/** Memoized: a row redraws when its own data, its own flags or the table's settings change. */
const AssignmentRow = memo(function AssignmentRow({ row, depth, ctx }: { row: AssignmentListItem; depth: number; ctx: RowContext }) {
  const isSelected = useRowState(ctx.rowState, (s) => s.selected.has(row.id));
  const isActive = useRowState(ctx.rowState, (s) => s.activeId === row.id);
  const isInspected = useRowState(ctx.rowState, (s) => s.inspectedId === row.id);
  const treeRow = ctx.tree ? (row as AssignmentTreeRow) : null;
  if (treeRow?.hidden) return <HiddenRow row={treeRow} ctx={ctx} />;
  // A row the search did not bring: context for the matches under it.
  const muted = treeRow !== null && !treeRow.matches;
  const term = treeRow?.matches ? ctx.tree?.search : undefined;
  const isExpanded = ctx.expanded.has(row.id);
  const deadline = deadlineText(row.dateOfExpectedCompletion, row.state);
  const note = deadlineNote(deadline);
  const canExpand = row.hasChildren && !ctx.searching;
  const solvers = row.solverList.map((s) => s.displayName);

  const onRowClick = (e: MouseEvent) => {
    if ((e.target as HTMLElement).closest('a, button, input')) return;
    if (ctx.selectionMode || e.metaKey || e.ctrlKey || e.shiftKey) ctx.actions.onSelectClick(row.id, e);
    else ctx.actions.onOpen(row.id);
  };

  const onLinkClick = (e: MouseEvent) => {
    e.stopPropagation();
    // ⌘/Ctrl/middle-click: let the browser open a new tab.
    if (e.metaKey || e.ctrlKey || e.button !== 0) return;
    e.preventDefault();
    // Keep keyboard focus on the row, not the link, so ↑↓ carry on from here.
    (e.currentTarget as HTMLElement).closest<HTMLElement>('tr[data-row-id]')?.focus();
    if (ctx.selectionMode || e.shiftKey) ctx.actions.onSelectClick(row.id, e);
    else ctx.actions.onOpen(row.id);
  };

  return (
    <Fragment>
      <TableRow
        hover
        selected={isSelected}
        data-row-id={row.id}
        data-has-children={canExpand}
        tabIndex={isActive ? 0 : -1}
        aria-selected={ctx.selectionMode ? isSelected : undefined}
        aria-current={isInspected ? 'true' : undefined}
        onFocus={(e) => {
          if (e.target !== e.currentTarget) return;
          ctx.setActiveId(row.id);
          ctx.actions.onRowFocus?.(row.id);
        }}
        onClick={onRowClick}
        onContextMenu={(e) => {
          e.preventDefault();
          ctx.openMenu(row, null, { top: e.clientY, left: e.clientX });
        }}
        sx={{
          cursor: 'pointer',
          outline: 'none',
          ...(isInspected && { bgcolor: 'action.selected', '&.MuiTableRow-hover:hover': { bgcolor: 'action.selected' } }),
          '&:focus-visible': { boxShadow: (t) => `inset 0 0 0 2px ${t.app.data.focus}` },
          '&:hover .row-menu, &:focus-within .row-menu, &:focus-visible .row-menu': { opacity: 1 },
        }}
      >
        {ctx.selectionMode && (
          <TableCell padding="checkbox" className="no-print">
            <Checkbox
              size="small"
              checked={isSelected}
              onChange={() => ctx.actions.onSelectClick(row.id, { shiftKey: false, metaKey: true, ctrlKey: false })}
              slotProps={{ input: { 'aria-label': `Select ${formatAssignmentCode(row.code)}` } }}
            />
          </TableCell>
        )}
        <TableCell
          sx={{ ...hideBelow.sm, ...oneLine, color: 'text.secondary', fontVariantNumeric: 'tabular-nums' }}
          title={formatAssignmentCode(row.code)}
        >
          <Marked text={formatAssignmentCode(row.code)} term={term} ignoreSpaces />
        </TableCell>
        <TableCell>
          <Box sx={{ display: 'flex', alignItems: 'flex-start', gap: 0.5, pl: depth * 2.5 }}>
            {!ctx.searching && (
              <Box sx={{ width: 28, height: 20, flexShrink: 0, display: 'flex', alignItems: 'center' }}>
                {canExpand && (
                  <IconButton
                    size="small"
                    aria-label={isExpanded ? 'Collapse sub-tasks' : 'Expand sub-tasks'}
                    aria-expanded={isExpanded}
                    onClick={(e) => {
                      e.stopPropagation();
                      ctx.setOpen(row.id, !isExpanded);
                    }}
                    // 28px hit area, laid out as 20px so the row keeps the height of the others.
                    sx={{ color: 'text.secondary', p: '4px', my: '-4px', ml: '-4px' }}
                  >
                    <ChevronRightRoundedIcon
                      fontSize="small"
                      sx={{ transform: isExpanded ? 'rotate(90deg)' : 'none', transition: (t) => `transform .16s ${t.app.easing}` }}
                    />
                  </IconButton>
                )}
              </Box>
            )}
            <Box sx={{ minWidth: 0 }}>
              <Box sx={{ display: 'flex', alignItems: 'center', gap: 0.75, flexWrap: 'wrap' }}>
                <Typography
                  component={Link}
                  to={`/assignments/${row.id}`}
                  onClick={onLinkClick}
                  tabIndex={-1}
                  variant="body2"
                  sx={{
                    fontWeight: muted ? 400 : 500,
                    color: muted ? 'text.secondary' : 'text.primary',
                    textDecoration: 'none',
                    overflowWrap: 'anywhere',
                  }}
                >
                  <Marked text={row.name} term={term} />
                </Typography>
                {row.isLocked && <LockOutlinedIcon titleAccess="Locked" sx={{ fontSize: 14, color: 'text.secondary' }} />}
                <LinkMark count={row.linkCount} />
              </Box>
              {(treeRow?.matchedInDescription || treeRow?.matchedInAttachment) && (
                <Typography variant="caption" component="div" sx={{
                  color: 'text.secondary'
                }}>
                  {treeRow.matchedInAttachment ? 'match in attachment' : 'match in description'}
                </Typography>
              )}
              {ctx.searching && row.parentCode && (
                <Typography variant="caption" component="div" sx={{
                  color: 'text.secondary'
                }}>
                  in {formatAssignmentCode(row.parentCode)} › {row.parentName}
                </Typography>
              )}
              {/* Narrow screens: number, state and deadline fold under the name. */}
              <Typography
                variant="caption"
                component="div"
                sx={{
                  color: 'text.secondary',
                  display: { xs: 'block', sm: 'none' },
                  '@media print': { display: 'none' }
                }}>
                {formatAssignmentCode(row.code)} ·{' '}
                {ctx.showState && <>{isOverdue(row) ? 'Overdue' : assignmentStateLabel(row)} · </>}
                <Box component="span" sx={{ whiteSpace: 'nowrap', color: (t) => deadlineColor(deadline, t, 'inherit') }}>
                  {note ? `${deadline.date} · ${note}` : deadline.date}
                </Box>
              </Typography>
            </Box>
          </Box>
        </TableCell>
        {ctx.showSections && (
          <TableCell sx={ctx.cols.sections} title={row.sections.map((c) => c.name).join(', ')}>
            <Typography variant="body2" sx={oneLine}>
              {row.sections.length ? row.sections.map((c) => c.name).join(', ') : '–'}
            </Typography>
          </TableCell>
        )}
        {ctx.showState && (
          <TableCell sx={hideBelow.sm}>
            <StateCell row={row} />
          </TableCell>
        )}
        <TableCell sx={ctx.cols.solver}>
          <Typography variant="body2" sx={oneLine}>
            {/* The hover card is only on the first name; "+N" keeps a title listing the others. */}
            {row.solverList[0] ? (
              <PersonHover guid={row.solverList[0].guid} displayName={solvers[0]}>
                {solvers[0]}
              </PersonHover>
            ) : (
              '–'
            )}
            {solvers.length > 1 && (
              <Box component="span" sx={{ color: 'text.secondary' }} title={solvers.slice(1).join(', ')}>
                {' '}+{solvers.length - 1}
              </Box>
            )}
          </Typography>
        </TableCell>
        <TableCell sx={hideBelow.sm} title={note ? `${deadline.date}, ${note}` : deadline.date}>
          {/* The date first, then "today / tomorrow / in N days / N days overdue" below. */}
          <Typography variant="body2" sx={{ ...oneLine, color: (t) => deadlineColor(deadline, t, t.palette.text.primary) }}>
            {deadline.date}
          </Typography>
          {note && (
            <Typography
              variant="caption"
              component="div"
              sx={{
                ...oneLine,
                color: (t) =>
                  deadline.overdue ? t.app.data.danger : deadline.approaching ? t.app.data.approaching : t.palette.text.secondary,
              }}
            >
              {note}
            </Typography>
          )}
        </TableCell>
        <TableCell sx={ctx.cols.percent}>
          <Meter value={row.percentFinished} />
        </TableCell>
        {/* No side padding: the column is 2.75rem, and the button with the cell's padding stuck
            2px out of the card (38px on touch). */}
        <TableCell sx={{ py: 0, px: 0, textAlign: 'center' }}>
          <IconButton
            className="row-menu"
            size="small"
            aria-label={`More actions: ${row.name}`}
            aria-haspopup="menu"
            onClick={(e) => {
              e.stopPropagation();
              ctx.openMenu(row, e.currentTarget);
            }}
            sx={{ opacity: 0, transition: (t) => `opacity .16s ${t.app.easing}`, '@media (hover: none)': { opacity: 1 } }}
          >
            <MoreHorizRoundedIcon fontSize="small" />
          </IconButton>
        </TableCell>
      </TableRow>
      {isExpanded && (treeRow ? <TreeChildRows parent={treeRow} ctx={ctx} /> : <ChildRows parent={row} depth={depth + 1} ctx={ctx} />)}
    </Fragment>
  );
});

/** Every column, shown or not: until the header is measured, and on paper. */
const columnCount = (ctx: RowContext) => (ctx.selectionMode ? 8 : 7) + (ctx.showSections ? 1 : 0) - (ctx.showState ? 0 : 1);

/**
 * Under an open node of the tree of matches: the path to the matches, or, once opened by hand,
 * every child (inline, so each keeps its muted or marked look and its own open path). In the plain
 * tree of the unfiltered "All" nothing is muted, so a long list goes in its own box as in the flat list.
 */
function TreeChildRows({ parent, ctx }: { parent: AssignmentTreeRow; ctx: RowContext }) {
  const results = ctx.tree!.results;
  const full = results.full.has(parent.id);
  const loaded = useQuery({
    queryKey: subordinatesKey(parent.id),
    queryFn: () => assignmentsApi.subordinates(parent.id),
    staleTime: 30_000,
    enabled: full,
  });
  if (full && results.boxed(loaded.data))
    return <LongChildList parent={parent} items={loaded.data!} depth={parent.depth + 1} ctx={ctx} />;
  const children = results.childrenOf(parent, full ? loaded.data : undefined);

  return (
    <>
      {children.map((child) => (
        <AssignmentRow key={child.id} row={child} depth={child.depth} ctx={ctx} />
      ))}
      {full && loaded.isPending && <LoadingRow ctx={ctx} depth={parent.depth + 1} />}
    </>
  );
}

function ChildRows({ parent, depth, ctx }: { parent: AssignmentListItem; depth: number; ctx: RowContext }) {
  const children = useQuery({
    queryKey: subordinatesKey(parent.id),
    queryFn: () => assignmentsApi.subordinates(parent.id),
    staleTime: 30_000,
  });

  if (children.isPending) return <LoadingRow ctx={ctx} depth={depth} />;
  if (!children.data?.length) return null;

  // Hundreds of children would bury the list: past the limit they get their own scrolling table.
  if (children.data.length > LONG_LIST_AFTER) return <LongChildList parent={parent} items={children.data} depth={depth} ctx={ctx} />;

  return (
    <>
      {children.data.map((child) => (
        <AssignmentRow key={child.id} row={child} depth={depth} ctx={ctx} />
      ))}
    </>
  );
}

/** A parent's children past LONG_LIST_AFTER: their own scrolling table in one full-width row. */
function LongChildList({ parent, items, depth, ctx }: { parent: AssignmentListItem; items: AssignmentListItem[]; depth: number; ctx: RowContext }) {
  // Only the box needs the whole selection.
  const selected = useRowState(ctx.rowState, (s) => s.selected);
  return (
    <TableRow>
      <TableCell colSpan={ctx.shownColumns ?? columnCount(ctx)} sx={{ p: 0, pl: depth * 2.5, borderBottom: 0 }}>
        <AssignmentTable
          rows={items}
          flat={false}
          showSections={ctx.showSections}
          showState={ctx.showState}
          selectionMode={ctx.selectionMode}
          selected={selected}
          onToggleAll={() => {}}
          actions={ctx.actions}
          compact
          scrollAfter={LONG_LIST_AFTER}
          scrollLabel={`Sub-tasks: ${parent.name}`}
        />
      </TableCell>
    </TableRow>
  );
}

export function SkeletonRows({ count, columns }: { count: number; columns: number }) {
  return (
    <>
      {Array.from({ length: count }, (_, i) => (
        <TableRow key={i} aria-hidden>
          <TableCell colSpan={columns}>
            <Skeleton variant="text" width={`${60 + ((i * 17) % 35)}%`} />
          </TableCell>
        </TableRow>
      ))}
    </>
  );
}

function RowMenu({
  menu,
  onClose,
  actions,
  onAddLink,
}: {
  menu: { row: AssignmentListItem; anchor: HTMLElement | null; position?: { top: number; left: number } } | null;
  onClose: () => void;
  actions: TableActions;
  /** "Add related…". */
  onAddLink: (source: LinkSource) => void;
}) {
  const toast = useToast();
  const row = menu?.row;
  // Whether the caller may add a sub-task is the server's answer, which the list row does not carry:
  // asked when the menu opens on an Ongoing row, shared with the quick view and Detail.
  const detail = useQuery({
    queryKey: ['assignments', 'detail', row?.id],
    queryFn: () => assignmentsApi.detail(row!.id),
    enabled: row !== undefined && row.state === AssignmentState.Ongoing,
  });

  const copy = async (text: string, done: string) => {
    onClose();
    try {
      await navigator.clipboard.writeText(text);
      toast(done);
    } catch {
      toast.error("Couldn't copy.");
    }
  };

  return (
    <Menu
      open={menu !== null}
      onClose={onClose}
      anchorEl={menu?.anchor}
      anchorReference={menu?.position ? 'anchorPosition' : 'anchorEl'}
      anchorPosition={menu?.position}
      slotProps={{ list: { 'aria-label': row ? `Actions: ${row.name}` : 'Actions' } }}
    >
      {row && [
        <MenuItem key="open" onClick={() => { onClose(); actions.onOpenFull(row.id); }}>
          Open
        </MenuItem>,
        <MenuItem
          key="tab"
          onClick={() => {
            onClose();
            window.open(`/assignments/${row.id}`, '_blank', 'noopener');
          }}
        >
          Open in new tab
        </MenuItem>,
        <MenuItem key="hierarchy" component={Link} to={hierarchyPath(row.id)} onClick={onClose}>
          Show hierarchy
        </MenuItem>,
        ...(detail.data?.id === row.id && canCreateSubtask(detail.data)
          ? [
              <MenuItem key="subtask" component={Link} to={newSubtaskPath(row.id)} onClick={onClose}>
                Create sub-task
              </MenuItem>,
            ]
          : []),
        <MenuItem key="related" onClick={() => { onClose(); onAddLink({ id: row.id, name: row.name, code: row.code }); }}>
          Add related…
        </MenuItem>,
        <MenuItem key="pin" onClick={() => { onClose(); actions.onTogglePin(row.id); }}>
          {actions.isPinned(row.id) ? 'Unpin' : 'Pin'}
        </MenuItem>,
        <MenuItem key="link" onClick={() => copy(`${window.location.origin}/assignments/${row.id}`, 'Link copied.')}>
          Copy link
        </MenuItem>,
        <MenuItem key="code" onClick={() => copy(formatAssignmentCode(row.code), 'Number copied.')}>
          Copy number
        </MenuItem>,
      ]}
    </Menu>
  );
}

