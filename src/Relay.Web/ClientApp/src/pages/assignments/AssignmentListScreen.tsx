import { useCallback, useEffect, useMemo, useRef, useState, type ReactNode } from 'react';
import { Navigate, useLocation, useNavigate } from 'react-router';
import ChevronLeftRoundedIcon from '@mui/icons-material/ChevronLeftRounded';
import ChevronRightRoundedIcon from '@mui/icons-material/ChevronRightRounded';
import PrintOutlinedIcon from '@mui/icons-material/PrintOutlined';
import {
  Box,
  Button,
  FormControlLabel,
  GlobalStyles,
  IconButton,
  LinearProgress,
  Stack,
  Switch,
  Table,
  TableBody,
  Tooltip,
  Typography,
  useMediaQuery,
  type Theme,
} from '@mui/material';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { assignmentsApi } from '../../api/clients/assignments';
import { ApiError } from '../../api/http';
import { ExportFormat, type AssignmentListItem, type AssignmentTreeRow, type ListAssignmentsSortField } from '../../api/contracts';
import { BulkActionBar } from '../../components/BulkActionBar';
import { ConfirmDialog } from '../../components/ConfirmDialog';
import { EmptyState } from '../../components/EmptyState';
import { PageHeader } from '../../components/PageHeader';
import { SearchField } from '../../components/SearchField';
import { SegmentedControl, type Segment } from '../../components/SegmentedControl';
import { Surface } from '../../components/Surface';
import { useToast } from '../../context/toast';
import { usePrinting } from '../../hooks/usePrinting';
import { deleteConfirmText, plural } from '../../lib/plural';
import { AssignmentInspector, InspectorPlaceholder, InspectorSlot } from './AssignmentInspector';
import { AssignmentTable, SkeletonRows, TABLE_SCROLL_ATTR, type TableActions } from './AssignmentTable';
import { ExportMenu } from './ExportMenu';
import { FilterTokens, FiltersButton, type FilterLookups } from './AssignmentFilters';
import { emptyView, isFiltered, readStoredView } from './listView';
import { PRINT_MAX_ROWS, usePins, useSelection, type ListViewState } from './useListPage';
import { useTreeResults } from './treeResults';

/**
 * A list on paper: landscape, so every column fits; the rows in full, not in their scroll box; a
 * row never split across pages, the header on every page.
 */
const listPrintStyles = (
  <GlobalStyles
    styles={{
      '@page': { size: 'A4 landscape', margin: '12mm' },
      '@media print': {
        // At full size the columns are ~12 % wider than A4 landscape: the whole list prints at
        // 87.5 % (everything is in rem), and the table may then be as narrow as the paper.
        html: { fontSize: '87.5%' },
        table: { minWidth: '0 !important' },
        [`[${TABLE_SCROLL_ATTR}]`]: { maxHeight: 'none !important', overflow: 'visible !important' },
        'thead': { display: 'table-header-group' },
        'thead th': { position: 'static !important' },
        'tr': { breakInside: 'avoid' },
      },
    }}
  />
);

/** Opens a list the way it was left: a bare URL restores the remembered view; a link with its own view wins. */
export function RememberedView({ storageKey, children }: { storageKey: string; children: ReactNode }) {
  const location = useLocation();
  if (location.search === '') {
    const stored = readStoredView(storageKey);
    if (stored) return <Navigate to={{ pathname: location.pathname, search: `?${stored}` }} replace />;
  }
  return <>{children}</>;
}

export interface ListData {
  rows: AssignmentListItem[];
  total: number | undefined;
  /** The tree of matches: how many assignments match (`total` counts its trees). */
  matchCount?: number;
  isPending: boolean;
  isFetching: boolean;
  isFetchingNextPage: boolean;
  hasNextPage: boolean;
  error: unknown;
  fetchNextPage: () => void;
  refetch: () => void;
  /** Every row of the view (up to the print cap), for "Print". */
  loadAll: () => Promise<void>;
}

/**
 * The list page recipe: header, search + Filters + Select, tokens, one
 * segmented control with counts, the table with continuous scroll, the inspector beside it on wide
 * screens, selection mode with export and delete. Tasks, Personal view and Overdue
 * deadline are this screen with a different segment and data source.
 */
export function AssignmentListScreen<S extends string | number | null>({
  title,
  subtitle,
  headerAction,
  list,
  lookups,
  segment,
  summary,
  data,
  flat,
  tree,
  subsToggle = false,
  showSections = false,
  showState = true,
  exportList,
  emptyMessage,
  emptyAction,
}: {
  title: string;
  subtitle: string;
  headerAction?: ReactNode;
  list: ListViewState;
  lookups: FilterLookups;
  /** The one segmented control above the table; a page with `summary` may go without. */
  segment?: { label: string; value: S; items: Segment<S>[]; onChange: (value: S) => void };
  /** Above the search, in place of a segment (Personal view's role tiles). */
  summary?: ReactNode;
  data: ListData;
  flat: boolean;
  /**
   * The rows are the tree of matches. `departmentId` is the open list's department,
   * for "Expand a level"; null on Personal view. With `plain` the rows are an unfiltered
   * top-level list that only borrows the tree for the level buttons and inline children: its counts
   * and print line stay those of the plain list, and opened children are not muted.
   */
  tree?: { departmentId: number | null; plain?: boolean };
  /** Shows "Flat list": on, every level in one flat list; off, the tree of matches. */
  subsToggle?: boolean;
  showSections?: boolean;
  showState?: boolean;
  exportList: {
    run: (format: ExportFormat, includeSubAssignments: boolean, ids?: number[]) => void;
    pending: boolean;
    allowSubAssignments: boolean;
  };
  emptyMessage: string;
  emptyAction?: ReactNode;
}) {
  const navigate = useNavigate();
  const toast = useToast();
  const queryClient = useQueryClient();
  const { view, viewKey, update, inspectorMode, canDock, setDocked, inspectedId, setInspected } = list;
  const docked = inspectorMode === 'docked';
  // Paper has no inspector: a docked list prints every column.
  const onPaper = usePrinting();
  const plainTree = tree?.plain ?? false;
  // Keyed on `hasTree`, not `tree`: the page passes a new object each render, which would rebuild every row.
  const hasTree = !!tree;
  const treeRows = useMemo(
    () =>
      !hasTree
        ? []
        : plainTree
        ? data.rows.map((r): AssignmentTreeRow => ({
            ...r, depth: 0, matches: true, hidden: false, matchedInDescription: false, matchedInAttachment: false,
          }))
        : (data.rows as AssignmentTreeRow[]),
    [hasTree, plainTree, data.rows],
  );
  const treeState = useTreeResults(treeRows, viewKey, tree?.departmentId ?? null, { plain: plainTree });
  // The tree of matches counts and prints matches; a plain tree is still the list of top-level tasks.
  const matchTree = !!tree && !plainTree;
  // A placeholder for a task the reader may not open is no row to select.
  const rowIds = useMemo(() => data.rows.filter((r) => !(r as AssignmentTreeRow).hidden).map((r) => r.id), [data.rows]);
  const shownCount = matchTree ? data.matchCount : data.total;
  const selection = useSelection(rowIds, viewKey);
  const pins = usePins();
  const [confirmDelete, setConfirmDelete] = useState(false);
  // Sub-tasks that go with the selected tasks, asked before the dialog opens.
  const [deleteSubTasks, setDeleteSubTasks] = useState(0);

  const askDelete = useMutation({
    mutationFn: () => assignmentsApi.deleteImpact([...selection.selected]),
    onSuccess: (impact) => {
      setDeleteSubTasks(impact.subTaskCount);
      setConfirmDelete(true);
    },
    onError: () => toast.error("Couldn't find out what the delete would remove."),
  });

  const deleteSelected = useMutation({
    // One after another: a parent takes its sub-tasks with it, so a selected sub-task may be gone already.
    mutationFn: async () => {
      for (const id of selection.selected) {
        try {
          await assignmentsApi.delete(id);
        } catch (error) {
          if (!(error instanceof ApiError && error.status === 404)) throw error;
        }
      }
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['assignments'] });
      toast('Selected tasks deleted.');
      selection.exit();
      setConfirmDelete(false);
    },
    onError: () => {
      queryClient.invalidateQueries({ queryKey: ['assignments'] });
      toast.error("Some tasks couldn't be deleted.");
      setConfirmDelete(false);
    },
  });

  const closeInspector = useCallback(() => {
    const id = inspectedId;
    setInspected(null);
    // Back to where the reader was in the list.
    if (id !== null) requestAnimationFrame(() => document.querySelector<HTMLElement>(`tr[data-row-id="${id}"]`)?.focus());
  }, [inspectedId, setInspected]);

  useEffect(() => {
    if (inspectedId === null) return;
    const onKey = (e: KeyboardEvent) => {
      const target = e.target as HTMLElement | null;
      const typing = target && (target.isContentEditable || ['INPUT', 'TEXTAREA', 'SELECT'].includes(target.tagName));
      if (e.key === 'Escape' && !e.defaultPrevented && !typing && !document.querySelector('.MuiModal-root')) closeInspector();
    };
    document.addEventListener('keydown', onKey);
    return () => document.removeEventListener('keydown', onKey);
  }, [inspectedId, closeInspector]);

  const actions: TableActions = {
    // Room for the inspector (docked or floating) opens it; narrow screens go to the full page.
    onOpen: (id) => (inspectorMode !== 'none' ? setInspected(id) : navigate(`/assignments/${id}`)),
    onOpenFull: (id) => navigate(`/assignments/${id}`),
    onRowFocus: (id) => inspectedId !== null && id !== inspectedId && setInspected(id),
    onSelectClick: selection.onSelectClick,
    isPinned: pins.isPinned,
    onTogglePin: pins.toggle,
  };

  const onSort = (field: ListAssignmentsSortField) =>
    update(field === view.sortBy ? { sortDescending: !view.sortDescending } : { sortBy: field, sortDescending: false });
  const setQuery = useCallback((q: string) => update({ q }), [update]);
  const clearAll = () => update({ ...emptyView, sortBy: view.sortBy, sortDescending: view.sortDescending, subs: view.subs });

  const loadMore = useCallback(() => {
    if (data.hasNextPage && !data.isFetchingNextPage) data.fetchNextPage();
  }, [data]);

  const columns = (selection.selectionMode ? 8 : 7) + (showSections ? 1 : 0);

  // "Print": load the whole view, then print once it is on the page.
  const toastError = toast.error;
  const [printing, setPrinting] = useState(false);
  const printAll = async () => {
    setPrinting(true);
    try {
      await data.loadAll();
    } catch {
      setPrinting(false);
      toastError("Couldn't load the list for printing.");
    }
  };
  useEffect(() => {
    if (!printing || data.isFetching || (data.hasNextPage && data.rows.length < PRINT_MAX_ROWS)) return;
    setPrinting(false);
    // Outside the commit, so the switch to the light theme on `beforeprint` can render first.
    // Not cleared on re-render: setPrinting(false) re-renders at once and would cancel it.
    window.setTimeout(() => window.print(), 0);
  }, [printing, data.isFetching, data.hasNextPage, data.rows.length]);

  const printDisabled = printing || shownCount === undefined || shownCount === 0;
  const phone = useMediaQuery((t: Theme) => t.breakpoints.down('sm'), { noSsr: true });

  return (
    <Box sx={{ maxWidth: docked ? 1640 : 1240, mx: 'auto' }}>
      {listPrintStyles}
      <PageHeader
        title={title}
        subtitle={subtitle}
        actions={
          <Box className="no-print" sx={{ display: 'contents' }}>
            {/* On a phone Print and Export are symbols beside the page's main action: as
                labelled buttons they took a row each, and the header most of the first screen. */}
            {phone ? (
              <Tooltip title="Print">
                <span>
                  <IconButton aria-label="Print" onClick={() => void printAll()} disabled={printDisabled}>
                    <PrintOutlinedIcon />
                  </IconButton>
                </span>
              </Tooltip>
            ) : (
              <Button color="inherit" startIcon={<PrintOutlinedIcon />} onClick={() => void printAll()} disabled={printDisabled}>
                {printing ? 'Preparing print…' : 'Print'}
              </Button>
            )}
            <ExportMenu
              count={shownCount}
              pending={exportList.pending}
              allowSubAssignments={exportList.allowSubAssignments}
              onExport={(format, withSubs) => exportList.run(format, withSubs)}
              iconOnly={phone}
            />
            {headerAction}
          </Box>
        }
      />

      {summary && <Box sx={{ mb: 2.5 }}>{summary}</Box>}

      <Stack spacing={1.5} sx={{ mb: 2 }}>
        <Stack
          direction="row"
          spacing={1}
          useFlexGap
          className="no-print"
          sx={{
            flexWrap: 'wrap',
            alignItems: 'center'
          }}>
          <Box sx={{ flexGrow: 1, flexBasis: { xs: '100%', sm: 0 }, maxWidth: { sm: 560 } }}>
            <SearchField value={view.q} onChange={setQuery} label="Search tasks" placeholder="Search name, number, description or attachment" />
          </Box>
          {subsToggle && (
            // FormControlLabel pulls itself 11px left for a padded control; this switch has no
            // padding, so the pull put the track 11px out of the gutter on a phone (where it wraps to
            // the start of a line) and ~4px from the search field beside it (sm+, its own gap there).
            <FormControlLabel
              control={<Switch size="small" checked={view.subs} onChange={(_, subs) => update({ subs })} />}
              label="Flat list"
              sx={{ flexShrink: 0, ml: { xs: 0, sm: 1 }, mr: 0.5, '& .MuiFormControlLabel-label': { fontSize: '0.875rem' } }}
            />
          )}
          <FiltersButton view={view} lookups={lookups} onChange={update} />
          {!selection.selectionMode && (
            <Button
              onClick={() => selection.setSelectionMode(true)}
              sx={{ flexShrink: 0, bgcolor: 'action.hover', color: 'text.primary', px: 1.75 }}
            >
              Select
            </Button>
          )}
        </Stack>
        <FilterTokens view={view} lookups={lookups} onChange={update} />
        <Stack
          direction="row"
          useFlexGap
          spacing={2}
          sx={{
            alignItems: 'center',
            justifyContent: segment ? 'space-between' : 'flex-end',
            flexWrap: 'wrap'
          }}>
          {segment && (
            <SegmentedControl label={segment.label} value={segment.value} segments={segment.items} onChange={segment.onChange} />
          )}
          <Stack
            direction="row"
            spacing={1}
            sx={{
              alignItems: 'center',
              ml: 'auto'
            }}>
            {tree && (
              <Stack direction="row" spacing={0.5} className="no-print">
                <Button
                  size="small"
                  color="inherit"
                  startIcon={<ChevronLeftRoundedIcon />}
                  disabled={!treeState.canCollapse}
                  onClick={treeState.collapseLevel}
                >
                  Collapse a level
                </Button>
                <Button
                  size="small"
                  color="inherit"
                  endIcon={<ChevronRightRoundedIcon />}
                  disabled={!treeState.canExpand}
                  onClick={() => void treeState.expandLevel()}
                >
                  {treeState.expanding ? 'Expanding…' : 'Expand a level'}
                </Button>
              </Stack>
            )}
            {shownCount !== undefined && (
              <Typography
                variant="body2"
                sx={{
                  color: 'text.secondary',
                  display: { xs: 'none', sm: 'block' },
                  flexShrink: 0
                }}>
                {matchTree
                  ? `${shownCount} matching ${plural(shownCount, ['task', 'tasks'])}`
                  : `${shownCount}${subsToggle && !view.subs ? ' top-level' : ''} ${plural(shownCount, ['task', 'tasks'])}`}
              </Typography>
            )}
          </Stack>
        </Stack>
      </Stack>

      <Box className="no-print" sx={{ display: 'contents' }}>
        <BulkActionBar
          open={selection.selectionMode}
          count={selection.selected.size}
          cancelLabel="Done"
          deleting={deleteSelected.isPending || askDelete.isPending}
          onExport={() => exportList.run(ExportFormat.Xlsx, false, [...selection.selected])}
          onDelete={() => askDelete.mutate()}
          onCancel={selection.exit}
        />
      </Box>

      {data.total !== undefined && data.rows.length > 0 && (
        <Typography variant="body2" className="print-only" sx={{ mb: 1 }}>
          {matchTree && shownCount !== undefined
            ? data.hasNextPage
              ? `Printed part of ${shownCount} matching ${plural(shownCount, ['task', 'tasks'])}. The Print button prints the whole list.`
              : `${shownCount} matching ${plural(shownCount, ['task', 'tasks'])}`
            : data.rows.length < data.total
            ? `Printed ${data.rows.length} of ${data.total} ${plural(data.total, ['task', 'tasks'])}. The Print button prints the whole list.`
            : `${data.total} ${plural(data.total, ['task', 'tasks'])}`}
          {view.q && ` · search "${view.q}"`}
        </Typography>
      )}

      <Box
        sx={{
          display: 'grid',
          gap: 2.5,
          alignItems: 'start',
          gridTemplateColumns: docked ? 'minmax(0, 1fr) 420px' : 'minmax(0, 1fr)',
          '@media print': { display: 'block' },
        }}
      >
        {/* As tall as its rows: a Surface fills its grid cell, and this cell is as tall as the
            inspector beside it, which left a few rows over an empty card. */}
        <Surface padding={0} sx={{ height: 'auto' }}>
          <Box sx={{ position: 'relative' }}>
            {data.isFetching && !data.isFetchingNextPage && !data.isPending && (
              <LinearProgress sx={{ position: 'absolute', top: 0, left: 0, right: 0, height: 2, zIndex: 3 }} />
            )}
            {data.isPending ? (
              <Table aria-label="Tasks" aria-busy>
                <TableBody>
                  <SkeletonRows count={8} columns={columns} />
                </TableBody>
              </Table>
            ) : data.error ? (
              <EmptyState
                message="Couldn't load the tasks. Please try again."
                action={<Button onClick={data.refetch}>Try again</Button>}
              />
            ) : data.rows.length === 0 ? (
              isFiltered(view) ? (
                <EmptyState message="No task matches the search and filters." action={<Button onClick={clearAll}>Clear all</Button>} />
              ) : (
                <EmptyState message={emptyMessage} action={emptyAction} />
              )
            ) : (
              <AssignmentTable
                rows={tree ? treeState.tree.roots : data.rows}
                tree={tree ? { results: treeState.tree, search: view.q } : undefined}
                flat={flat}
                showSections={showSections}
                showState={showState}
                sort={{ sortBy: view.sortBy, sortDescending: view.sortDescending, onSort }}
                selectionMode={selection.selectionMode}
                selected={selection.selected}
                onToggleAll={selection.toggleAll}
                actions={actions}
                inspectedId={inspectedId}
                compact={docked && !onPaper}
                fillViewport
                footer={<LoadMore hasMore={data.hasNextPage} loading={data.isFetchingNextPage} onLoad={loadMore} />}
              />
            )}
          </Box>
        </Surface>
        <Box className="no-print" sx={{ display: 'contents' }}>
        {inspectedId !== null && (
          <InspectorSlot floating={!docked}>
            <AssignmentInspector
              key={inspectedId}
              id={inspectedId}
              isPinned={pins.isPinned(inspectedId)}
              onTogglePin={() => pins.toggle(inspectedId)}
              onInspect={setInspected}
              onClose={closeInspector}
              dock={canDock ? { docked, onChange: setDocked } : undefined}
              floating={!docked}
            />
          </InspectorSlot>
        )}
        {inspectedId === null && docked && <InspectorPlaceholder onUndock={() => setDocked(false)} />}
        </Box>
      </Box>

      <ConfirmDialog
        open={treeState.confirmCount !== null}
        title="Expand a level"
        text={`${treeState.confirmCount ?? 0} ${plural(treeState.confirmCount ?? 0, ['task opens', 'tasks open'])} at once. Loading may take a while.`}
        confirmLabel="Expand"
        pending={treeState.expanding}
        onConfirm={() => void treeState.confirmExpand()}
        onClose={treeState.cancelExpand}
      />

      <ConfirmDialog
        open={confirmDelete}
        title="Delete tasks"
        text={deleteConfirmText(selection.selected.size, deleteSubTasks)}
        confirmLabel="Delete"
        pending={deleteSelected.isPending}
        onConfirm={() => deleteSelected.mutate()}
        onClose={() => setConfirmDelete(false)}
      />
    </Box>
  );
}

/** Continuous scroll: the next batch loads before the end comes into view. The button is the fallback. */
function LoadMore({ hasMore, loading, onLoad }: { hasMore: boolean; loading: boolean; onLoad: () => void }) {
  const ref = useRef<HTMLDivElement>(null);

  useEffect(() => {
    const el = ref.current;
    if (!hasMore || !el || typeof IntersectionObserver === 'undefined') return;
    // The rows scroll inside the card, so watch that box: with the viewport as root the 400px
    // margin would not reach past the box's own edge.
    const root = el.closest<HTMLElement>(`[${TABLE_SCROLL_ATTR}]`);
    const observer = new IntersectionObserver(([entry]) => entry.isIntersecting && onLoad(), { root, rootMargin: '400px' });
    observer.observe(el);
    return () => observer.disconnect();
  }, [hasMore, onLoad]);

  if (!hasMore) return null;
  return (
    <Box ref={ref} className="no-print" sx={{ display: 'flex', justifyContent: 'center', py: 1.5, borderTop: 1, borderColor: 'divider' }}>
      <Button size="small" onClick={onLoad} disabled={loading}>
        {loading ? 'Loading…' : 'Load more'}
      </Button>
    </Box>
  );
}
