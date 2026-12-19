import { Link } from 'react-router';
import AddIcon from '@mui/icons-material/Add';
import { Button, useTheme } from '@mui/material';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { assignmentsApi } from '../api/clients/assignments';
import { AssignmentStateFilter } from '../api/contracts';
import type { Segment } from '../components/SegmentedControl';
import { useChosenDepartment } from '../context/department';
import { useSelectedYear } from '../context/year';
import { useCanCreateTopLevel } from '../hooks/useCanCreateTopLevel';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { AssignmentListScreen, RememberedView } from './assignments/AssignmentListScreen';
import { isFiltered, storageKeys, toParams, toRequest } from './assignments/listView';
import { useExport } from './assignments/useExport';
import { useInfiniteList, useListView, useLookups } from './assignments/useListPage';

/**
 * Tasks: the department's assignments for the year, segmented by state. Counts are every level.
 * "Flat list" on lists every level flat; off, a search or filter shows its matches as a tree
 *, and with neither the list is the top level.
 */
export function AssignmentsPage() {
  return (
    <RememberedView storageKey={storageKeys.assignments}>
      <AssignmentsList />
    </RememberedView>
  );
}

function AssignmentsList() {
  const theme = useTheme();
  const { data: department } = useChosenDepartment();
  const { year } = useSelectedYear();
  useDocumentTitle('Tasks');
  // "New task" is a top-level task: only for app admins and their department's admins and position holders.
  const canCreate = useCanCreateTopLevel();
  const newButton = canCreate ? (
    <Button component={Link} to="/assignments/new" variant="contained" startIcon={<AddIcon />}>
      New task
    </Button>
  ) : undefined;

  const list = useListView(storageKeys.assignments);
  const { view, viewKey } = list;
  const lookups = useLookups(department?.id);
  const exporter = useExport();

  const tree = !view.subs && isFiltered(view);
  const data = useInfiniteList(
    ['assignments', tree ? 'tree' : 'list', department?.id, year, viewKey],
    async (skip, take) => {
      if (!tree) {
        const page = await assignmentsApi.list(toRequest(view, department!.id, year, { skip, take }));
        return { rows: page.results, total: page.count };
      }
      const page = await assignmentsApi.listTree(toRequest(view, department!.id, year, { skip, take }));
      return { rows: page.results, total: page.count, taken: page.rootsTaken, matchCount: page.matchCount };
    },
    department !== undefined,
  );

  // A segment's number is what picking it lists: a pick is a filter, so the tree of matches at
  // every level. Counting every level always keeps the number from changing as it is picked.
  const countsView = { ...view, subs: true };
  const counts = useQuery({
    queryKey: ['assignments', 'counts', department?.id, year, toParams({ ...countsView, state: null }).toString()],
    queryFn: () => assignmentsApi.stateCounts(toRequest(countsView, department!.id, year, { skip: 0, take: 0 }, false)),
    enabled: department !== undefined,
    placeholderData: keepPreviousData,
    staleTime: 30_000,
  });
  const c = counts.data;
  const segments: Segment<AssignmentStateFilter | null>[] = [
    { value: null, label: 'All', count: c?.total },
    { value: AssignmentStateFilter.Ongoing, label: 'Ongoing', count: c?.ongoing },
    { value: AssignmentStateFilter.InReview, label: 'In review', count: c?.inReview },
    {
      value: AssignmentStateFilter.Overdue,
      label: 'Overdue',
      count: c?.overdue,
      countColor: c && c.overdue > 0 ? theme.app.data.danger : undefined,
    },
    { value: AssignmentStateFilter.Completed, label: 'Completed', count: c?.completed },
    { value: AssignmentStateFilter.Canceled, label: 'Canceled', count: c?.canceled },
  ];

  return (
    <AssignmentListScreen
      title="Tasks"
      subtitle={department ? `${department.abbreviation || department.departmentName} · ${year}` : `${year}`}
      headerAction={newButton}
      list={list}
      lookups={lookups}
      segment={{ label: 'Task state', value: view.state, items: segments, onChange: (state) => list.update({ state }) }}
      data={data}
      flat={view.subs}
      // Unfiltered "All" is a plain list that still gets the level buttons.
      tree={department ? (tree ? { departmentId: department.id } : !view.subs ? { departmentId: department.id, plain: true } : undefined) : undefined}
      subsToggle
      exportList={{
        pending: exporter.isPending,
        allowSubAssignments: true,
        run: (format, includeSubAssignments, ids) =>
          department &&
          exporter.mutate(() =>
            assignmentsApi.exportList({
              // The tree exports its matches at every level, as the flat list does.
              filters: toRequest(tree ? { ...view, subs: true } : view, department.id, year, { skip: 0, take: 0 }),
              format,
              includeSubAssignments,
              ids: ids ?? null,
            }),
          ),
      }}
      emptyMessage={`No tasks here in ${year} yet.`}
      emptyAction={newButton}
    />
  );
}
