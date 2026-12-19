import { keepPreviousData, useQueries, useQuery } from '@tanstack/react-query';
import { useTheme } from '@mui/material';
import { assignmentsApi } from '../api/clients/assignments';
import type { Segment } from '../components/SegmentedControl';
import { useChosenDepartment } from '../context/department';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { AssignmentListScreen, RememberedView } from './assignments/AssignmentListScreen';
import { lateRequest, oldestFirst } from './assignments/lateRequest';
import { storageKeys, toParams } from './assignments/listView';
import { useExport } from './assignments/useExport';
import { useInfiniteList, useListView, useLookups } from './assignments/useListPage';

/**
 * Overdue work at every level, for one year or all of them (see `lateRequest`), with search,
 * filters, export and the inspector for free.
 */
export function LatePage() {
  return (
    <RememberedView storageKey={storageKeys.late}>
      <LateList />
    </RememberedView>
  );
}

function LateList() {
  const theme = useTheme();
  const { data: department } = useChosenDepartment();
  useDocumentTitle('Overdue tasks');

  const list = useListView(storageKeys.late, oldestFirst);
  const { view, viewKey } = list;
  const lookups = useLookups(department?.id);
  const exporter = useExport();

  // Off "Flat list" (the default) the overdue matches show as a tree under their ancestors,
  // as on Tasks; on, today's flat list.
  const tree = !view.subs;
  const data = useInfiniteList(
    ['assignments', 'late-list', tree ? 'tree' : 'list', department?.id, viewKey],
    async (skip, take) => {
      const request = lateRequest(view, department!.id, view.year, { skip, take });
      if (!tree) {
        const page = await assignmentsApi.list(request);
        return { rows: page.results, total: page.count };
      }
      const page = await assignmentsApi.listTree(request);
      return { rows: page.results, total: page.count, taken: page.rootsTaken, matchCount: page.matchCount };
    },
    department !== undefined,
  );

  const years = useQuery({
    queryKey: ['assignments', 'active-years', department?.id],
    queryFn: async () =>
      (await assignmentsApi.activeYears(department!.id)).map((y) => y.year).sort((a, b) => b - a),
    enabled: department !== undefined,
    staleTime: 5 * 60_000,
  });

  // One count per segment, from the same query as the list, so each number is what its list shows.
  const scopes: (number | null)[] = [null, ...(years.data ?? [])];
  const countsKey = toParams({ ...view, year: null }, oldestFirst).toString();
  const counts = useQueries({
    queries: scopes.map((year) => ({
      queryKey: ['assignments', 'late-counts', department?.id, year, countsKey],
      queryFn: () => assignmentsApi.stateCounts(lateRequest(view, department!.id, year, { skip: 0, take: 0 })),
      enabled: department !== undefined,
      placeholderData: keepPreviousData,
      staleTime: 30_000,
    })),
  });

  const segments: Segment<number | null>[] = scopes.map((year, i) => {
    const overdue = counts[i]?.data?.overdue;
    return {
      value: year,
      label: year === null ? 'All years' : String(year),
      count: overdue,
      countColor: overdue ? theme.app.data.danger : undefined,
    };
  });

  return (
    <AssignmentListScreen
      title="Overdue tasks"
      subtitle={
        department
          ? `Unfinished tasks past their deadline · ${department.abbreviation || department.departmentName}`
          : 'Unfinished tasks past their deadline'
      }
      list={list}
      lookups={lookups}
      segment={{ label: 'Year', value: view.year, items: segments, onChange: (year) => list.update({ year }) }}
      data={data}
      flat={view.subs}
      tree={tree && department ? { departmentId: department.id } : undefined}
      subsToggle
      showSections
      showState={tree}
      exportList={{
        pending: exporter.isPending,
        allowSubAssignments: false,
        run: (format, _subs, ids) =>
          department &&
          exporter.mutate(() =>
            assignmentsApi.exportList({
              // The tree exports its matches at every level, as the flat list does.
              filters: lateRequest(tree ? { ...view, subs: true } : view, department.id, view.year, { skip: 0, take: 0 }),
              format,
              includeSubAssignments: false,
              ids: ids ?? null,
            }),
          ),
      }}
      emptyMessage="Nothing is overdue."
    />
  );
}
