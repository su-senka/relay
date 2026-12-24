import { Navigate, useLocation } from 'react-router';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { assignmentsApi } from '../api/clients/assignments';
import {
  AssignmentParticipation,
  type AssignmentListItem,
  type ListPersonalAssignmentsRequest,
  type PersonalAssignmentItem,
} from '../api/contracts';
import { useChosenDepartment } from '../context/department';
import { useSelectedYear } from '../context/year';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { countsFor, participationCards } from '../lib/participation';
import { AssignmentListScreen, RememberedView } from './assignments/AssignmentListScreen';
import { RoleTiles } from './assignments/RoleTiles';
import { defaultSort, storageKeys, toParams, type ListView, type SortDefault } from './assignments/listView';
import { useExport } from './assignments/useExport';
import { useInfiniteList, useListView, useLookups } from './assignments/useListPage';

/**
 * Personal view starts with "Flat list" on: people are as often on a sub-task as on a
 * top-level one. Off, the person's tasks come as a tree under their ancestors: being on a task is itself the filter. Its tiles pick role and state.
 */
const personalDefaults: SortDefault = { sortBy: defaultSort, sortDescending: false, subs: true, withPicks: true };

/** A personal row in the shape the shared table reads. The personal list is flat across levels. */
function toListItem(p: PersonalAssignmentItem): AssignmentListItem {
  return {
    ...p,
    description: '',
    coworkers: [],
    sections: [],
    category: null,
    hasChildren: false,
    isTransfered: false,
    responsible: null,
    isLocked: p.isLocked ?? false,
    parentCode: p.parentCode ?? null,
    parentName: p.parentName ?? null,
  };
}

function toPersonalRequest(view: ListView, year: number, page: { skip: number; take: number }): ListPersonalAssignmentsRequest {
  return {
    yearFilter: year,
    codeSearchValue: '',
    nameSearchValue: '',
    descriptionSearchValue: '',
    search: view.q || null,
    includeSubAssignments: view.subs,
    codePrefix: view.codePrefix || null,
    teamId: view.team,
    selectedStates: [],
    selectedSectionIds: view.sections,
    selectedCategoryIds: view.categories,
    selectedSolverGuid: view.solver?.guid ?? null,
    selectedCoworkerGuid: view.coworker?.guid ?? null,
    dateCompletedFrom: view.from,
    dateCompletedTo: view.to,
    selectedTags: view.tags,
    assignmentParticipation: null,
    picks: view.picks,
    sortBy: view.sortBy,
    sortDescending: view.sortDescending,
    skip: page.skip,
    take: page.take,
  };
}

/**
 * Personal view: what the signed-in person is on, for the year, as role tiles: a tile's total
 * picks the role, its state rows the role and the state, as many as wanted. The tiles are the only
 * role and state filter here. The profile's role cards still link here by router state; the
 * dashboard's state links by `?s=`, which picks that state in every tile.
 */
export function PersonalPage() {
  const location = useLocation();
  const participation = (location.state as { participation?: AssignmentParticipation | null } | null)?.participation;
  // A link from the profile carries the role in router state: turn it into the URL's view.
  const search = participation != null && location.search === '' ? `?r=${participation}` : null;

  return search ? (
    <Navigate to={{ pathname: location.pathname, search }} replace />
  ) : (
    <RememberedView storageKey={storageKeys.personal}>
      <PersonalList />
    </RememberedView>
  );
}

function PersonalList() {
  const { data: department } = useChosenDepartment();
  const { year } = useSelectedYear();
  useDocumentTitle('Personal view');

  const list = useListView(storageKeys.personal, personalDefaults);
  const { view, viewKey } = list;
  const lookups = useLookups(department?.id);
  const exporter = useExport();

  const tree = !view.subs;
  const data = useInfiniteList(
    ['assignments', tree ? 'personal-tree' : 'personal', year, viewKey],
    async (skip, take) => {
      if (!tree) {
        const page = await assignmentsApi.personalList(toPersonalRequest(view, year, { skip, take }));
        return { rows: page.items.map(toListItem), total: page.totalCount };
      }
      const page = await assignmentsApi.personalListTree(toPersonalRequest(view, year, { skip, take }));
      return { rows: page.results, total: page.count, taken: page.rootsTaken, matchCount: page.matchCount };
    },
    true,
  );

  // The list's year, filters and search, not its tile selection: each tile's number is what its
  // list shows, and the other tiles keep theirs.
  const countsView = { ...view, picks: [] };
  const counts = useQuery({
    queryKey: ['assignments', 'personal-counts', year, toParams(countsView).toString()],
    queryFn: () => assignmentsApi.personalListCounts(toPersonalRequest(countsView, year, { skip: 0, take: 0 })),
    placeholderData: keepPreviousData,
  });
  const tiles = participationCards.map((card) => ({
    ...card,
    counts: counts.data ? countsFor(counts.data, card.participation) : undefined,
  }));

  return (
    <AssignmentListScreen
      title="Personal view"
      subtitle={`Tasks you're involved in · ${year}`}
      list={list}
      lookups={lookups}
      summary={<RoleTiles tiles={tiles} picks={view.picks} onChange={(picks) => list.update({ picks })} />}
      data={data}
      flat={!tree}
      tree={tree ? { departmentId: null } : undefined}
      subsToggle
      exportList={{
        pending: exporter.isPending,
        allowSubAssignments: false,
        run: (format, _subs, ids) =>
          exporter.mutate(() =>
            assignmentsApi.exportPersonal({
              filters: toPersonalRequest({ ...view, subs: true }, year, { skip: 0, take: 0 }),
              format,
              ids: ids ?? null,
            }),
          ),
      }}
      emptyMessage={`You're not involved in any task in ${year}.`}
    />
  );
}

