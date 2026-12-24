import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router';
import { ThemeProvider } from '@mui/material';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import {
  AssignmentParticipation,
  AssignmentState,
  AssignmentStateFilter,
  ListAssignmentsSortField,
} from '../api/contracts';
import { ToastProvider } from '../components/ToastProvider';
import { DepartmentContext } from '../context/department';
import { buildTheme } from '../theme';
import { LatePage } from './LatePage';
import { PersonalPage } from './PersonalPage';

const mocks = vi.hoisted(() => ({
  personalList: vi.fn(),
  personalListTree: vi.fn(),
  personalCounts: vi.fn(),
  personalListCounts: vi.fn(),
  exportPersonal: vi.fn(),
  list: vi.fn(),
  listTree: vi.fn(),
  stateCounts: vi.fn(),
  activeYears: vi.fn(),
}));

vi.mock('../api/clients/assignments', () => ({
  assignmentsApi: {
    personalList: mocks.personalList,
    personalListTree: mocks.personalListTree,
    personalCounts: mocks.personalCounts,
    personalListCounts: mocks.personalListCounts,
    exportPersonal: mocks.exportPersonal,
    list: mocks.list,
    listTree: mocks.listTree,
    stateCounts: mocks.stateCounts,
    activeYears: mocks.activeYears,
    pinned: vi.fn().mockResolvedValue([]),
    subordinates: vi.fn().mockResolvedValue([]),
    links: vi.fn().mockResolvedValue([]),
    delete: vi.fn(),
  },
}));
vi.mock('../api/clients/lookups', () => ({
  categoriesApi: { forDepartment: vi.fn().mockResolvedValue([]) },
  sectionsLookupApi: { forDepartment: vi.fn().mockResolvedValue([]) },
  tagsApi: { all: vi.fn().mockResolvedValue([]) },
  peopleApi: { search: vi.fn().mockResolvedValue([]) },
}));
vi.mock('../auth/useUser', () => ({ useUser: () => ({ data: { id: 'me', name: 'Me' } }) }));
vi.mock('../api/http', async (orig) => ({ ...(await orig<typeof import('../api/http')>()), saveBlob: vi.fn() }));

const department = { id: 1, code: 5, departmentName: 'Department', abbreviation: 'DEP', admins: [], config: null };

function render_(path: string | { pathname: string; state: unknown }, element: React.ReactNode, route: string) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={client}>
      <ThemeProvider theme={buildTheme('light')}>
        <ToastProvider>
          <MemoryRouter initialEntries={[path]}>
            <DepartmentContext.Provider value={{ department, setDepartment: () => {}, canChange: false, allDepartments: [department] }}>
              <Routes>
                <Route path={route} element={element} />
              </Routes>
            </DepartmentContext.Provider>
          </MemoryRouter>
        </ToastProvider>
      </ThemeProvider>
    </QueryClientProvider>,
  );
}

const personalItem = {
  id: 7, parentId: 3, parentCode: '26003', parentName: 'Café', isLocked: false, level: 1, code: '26003001',
  name: 'Budget inputs', state: AssignmentState.Ongoing,   dateStarted: '2026-01-01', dateOfExpectedCompletion: '2099-01-01T00:00:00', percentFinished: 20, dateClosed: null,
  solverList: [], departments: [],
};

const role = (prefix: string, total: number, overdue = 0, inReview = 0) => ({
  [`${prefix}TotalCount`]: total, [`${prefix}OngoingCount`]: total - overdue - inReview, [`${prefix}OverdueCount`]: overdue,
  [`${prefix}InReviewCount`]: inReview, [`${prefix}CompletedCount`]: 0, [`${prefix}CanceledCount`]: 0,
});
const counts = (n: number) => ({
  totalCount: n, totalCompleted: 0, totalOngoing: n - 2, totalOverdue: 1, totalCanceled: 0, totalInReview: 1,
  ...role('informed', 0), ...role('coworking', 0), ...role('responsible', 3, 1), ...role('created', 0), ...role('owner', 2, 0, 1),
});

describe('PersonalPage', () => {
  beforeEach(() => {
    window.localStorage.clear();
    mocks.personalList.mockReset().mockResolvedValue({ items: [personalItem], totalCount: 1, pageSize: 50, pageNumber: 1 });
    mocks.personalListCounts.mockReset().mockResolvedValue(counts(4));
  });

  const lastRequest = () => mocks.personalList.mock.calls.at(-1)![0];

  it('shows a tile per role, with counts for the selected year', async () => {
    render_('/personal', <PersonalPage />, '/personal');

    const solver = await screen.findByRole('button', { name: 'Solver 3' });
    expect(mocks.personalListCounts.mock.calls[0][0]).toMatchObject({ yearFilter: new Date().getFullYear() });
    expect(lastRequest()).toMatchObject({ sortBy: ListAssignmentsSortField.Code, search: null, picks: [] });
    const tiles = within(screen.getByRole('group', { name: 'My roles' }));
    for (const title of ['All', 'Solver', 'Coworker', 'Informed', 'Responsible', 'Created'])
      expect(tiles.getByRole('button', { name: new RegExp(`^${title} \\d`) })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'All 4' })).toHaveAttribute('aria-pressed', 'true');

    fireEvent.click(solver);
    await waitFor(() => expect(lastRequest().picks).toEqual([{ participation: AssignmentParticipation.Responsible, state: null }]));
    expect(solver).toHaveAttribute('aria-pressed', 'true');
    expect(screen.getByRole('button', { name: 'All 4' })).toHaveAttribute('aria-pressed', 'false');
  });

  it('tile counts follow Filters and the search, but not the tile selection', async () => {
    render_('/personal?q=audit&df=2026-01-01&dt=2026-03-31', <PersonalPage />, '/personal');

    fireEvent.click(await screen.findByRole('button', { name: 'Solver 3' }));
    await waitFor(() => expect(lastRequest().picks).toHaveLength(1));

    for (const [request] of mocks.personalListCounts.mock.calls)
      expect(request).toMatchObject({
        search: 'audit',
        dateCompletedFrom: '2026-01-01',
        dateCompletedTo: '2026-03-31',
        picks: [],
      });
  });

  it('picks add up across tiles, and a second click drops a pick', async () => {
    render_('/personal', <PersonalPage />, '/personal');
    const R = AssignmentParticipation.Responsible;
    const O = AssignmentParticipation.Owner;

    fireEvent.click(await screen.findByRole('button', { name: 'Responsible: In review 1' }));
    fireEvent.click(screen.getByRole('button', { name: 'Solver: Overdue 1' }));
    await waitFor(() =>
      expect(lastRequest().picks).toEqual([
        { participation: O, state: AssignmentStateFilter.InReview },
        { participation: R, state: AssignmentStateFilter.Overdue },
      ]),
    );
    expect(screen.getByRole('button', { name: 'Responsible: In review 1' })).toHaveAttribute('aria-pressed', 'true');
    expect(screen.getByRole('button', { name: 'Solver: Overdue 1' })).toHaveAttribute('aria-pressed', 'true');

    // A second click drops it; the other stays.
    fireEvent.click(screen.getByRole('button', { name: 'Responsible: In review 1' }));
    await waitFor(() => expect(lastRequest().picks).toEqual([{ participation: R, state: AssignmentStateFilter.Overdue }]));
    expect(screen.getByRole('button', { name: 'Responsible: In review 1' })).toHaveAttribute('aria-pressed', 'false');

    // "All" clears every pick.
    fireEvent.click(screen.getByRole('button', { name: 'All 4' }));
    await waitFor(() => expect(lastRequest().picks).toEqual([]));
  });

  it('a tile total and its own state rows replace each other', async () => {
    render_('/personal', <PersonalPage />, '/personal');
    const R = AssignmentParticipation.Responsible;

    fireEvent.click(await screen.findByRole('button', { name: 'Solver: Overdue 1' }));
    fireEvent.click(screen.getByRole('button', { name: 'Solver: Ongoing 2' }));
    await waitFor(() => expect(lastRequest().picks).toHaveLength(2));

    fireEvent.click(screen.getByRole('button', { name: 'Solver 3' }));
    await waitFor(() => expect(lastRequest().picks).toEqual([{ participation: R, state: null }]));
    expect(screen.getByRole('button', { name: 'Solver: Overdue 1' })).toHaveAttribute('aria-pressed', 'false');

    fireEvent.click(screen.getByRole('button', { name: 'Solver: Overdue 1' }));
    await waitFor(() => expect(lastRequest().picks).toEqual([{ participation: R, state: AssignmentStateFilter.Overdue }]));
    expect(screen.getByRole('button', { name: 'Solver 3' })).toHaveAttribute('aria-pressed', 'false');
  });

  it('exports what the tiles pick', async () => {
    mocks.exportPersonal.mockReset().mockResolvedValue({ blob: new Blob(), fileName: 'my_tasks_2026.xlsx' });
    render_('/personal?sel=2:4,4:', <PersonalPage />, '/personal');

    fireEvent.click(await screen.findByRole('button', { name: 'Export' }));
    fireEvent.click(await screen.findByRole('menuitem', { name: 'Excel (.xlsx)' }));
    await waitFor(() => expect(mocks.exportPersonal).toHaveBeenCalled());
    expect(mocks.exportPersonal.mock.calls[0][0].filters.picks).toEqual([
      { participation: AssignmentParticipation.Responsible, state: AssignmentStateFilter.Overdue },
      { participation: AssignmentParticipation.Owner, state: null },
    ]);
  });

  it('has no State in Filters: the tiles are the state filter here', async () => {
    render_('/personal', <PersonalPage />, '/personal');

    fireEvent.click(await screen.findByRole('button', { name: /^Filters/ }));
    const filtry = await screen.findByRole('dialog', { name: 'Filters' });
    // In the dialog: the list's "State" column header carries the same name.
    expect(within(filtry).queryByLabelText('State')).not.toBeInTheDocument();
  });

  it('shows where a sub-assignment lives, since the list is flat', async () => {
    render_('/personal', <PersonalPage />, '/personal');
    expect(await screen.findByText('in 26 003 › Café')).toBeInTheDocument();
  });

  it('starts flat; "Flat list" off shows the tasks as a tree under their muted ancestors', async () => {
    mocks.personalListTree.mockResolvedValue({
      results: [
        { ...personalItem, id: 3, parentId: null, code: '26003', name: 'Café', depth: 0, matches: false, hidden: false,
          hasChildren: true, description: '', managerOwner: null, coworkers: [], sections: [], category: null,
          matchedInDescription: false, matchedInAttachment: false },
        { ...personalItem, depth: 1, matches: true, hidden: false, hasChildren: false, description: '', managerOwner: null,
          coworkers: [], sections: [], category: null, matchedInDescription: false, matchedInAttachment: false },
      ],
      count: 1, rootsTaken: 1, matchCount: 1,
    });
    render_('/personal', <PersonalPage />, '/personal');

    const toggle = await screen.findByRole('switch', { name: 'Flat list' });
    expect(toggle).toBeChecked();
    expect(lastRequest().includeSubAssignments).toBe(true);

    fireEvent.click(toggle);
    const ancestor = await screen.findByRole('link', { name: 'Café' });
    expect(mocks.personalListTree).toHaveBeenCalled();
    expect(ancestor).toHaveStyle({ fontWeight: '400' });
    expect(screen.getByRole('link', { name: 'Budget inputs' })).toHaveStyle({ fontWeight: '500' });
    // On screen, and on paper (print-only).
    expect(screen.getAllByText('1 matching task').map((el) => el.classList.contains('print-only'))).toEqual([false, true]);
    // The tree shows the parent itself, so no "v … ›" line.
    expect(screen.queryByText('in 26 003 › Café')).not.toBeInTheDocument();
  });

  it('a dashboard state link picks that state in every tile', async () => {
    render_('/personal?s=4', <PersonalPage />, '/personal');

    expect(await screen.findByRole('button', { name: 'Solver: Overdue 1' })).toHaveAttribute('aria-pressed', 'true');
    for (const title of ['All', 'Coworker', 'Informed', 'Responsible', 'Created'])
      expect(screen.getByRole('button', { name: new RegExp(`^${title}: Overdue`) })).toHaveAttribute('aria-pressed', 'true');
    expect(lastRequest().picks).toHaveLength(6);
    expect(lastRequest().picks.every((p: { state: unknown }) => p.state === AssignmentStateFilter.Overdue)).toBe(true);
    expect(lastRequest().selectedStates).toEqual([]);
  });

  it('opens on the role a profile card links to', async () => {
    render_({ pathname: '/personal', state: { participation: AssignmentParticipation.Informed } }, <PersonalPage />, '/personal');

    await waitFor(() => expect(lastRequest().picks).toEqual([{ participation: AssignmentParticipation.Informed, state: null }]));
    expect(await screen.findByRole('button', { name: 'Informed 0' })).toHaveAttribute('aria-pressed', 'true');
  });
});

describe('LatePage', () => {
  beforeEach(() => {
    window.localStorage.clear();
    mocks.activeYears.mockReset().mockResolvedValue([
      { year: 2025, totalPrimary: 0, totalSecondary: 0, totalUnclosed: 0 },
      { year: 2026, totalPrimary: 0, totalSecondary: 0, totalUnclosed: 0 },
    ]);
    mocks.stateCounts.mockReset().mockImplementation(async (r: { year: number | null }) => ({
      total: 0, ongoing: 0, inReview: 0, completed: 0, canceled: 0, overdue: r.year === null ? 5 : r.year === 2026 ? 4 : 1,
    }));
    mocks.list.mockReset().mockResolvedValue({
      results: [{
        id: 9, parentId: null, level: 0, code: '25007', name: 'Old audit', description: '', state: AssignmentState.Ongoing,
        managerOwner: null, solverList: [], coworkers: [], dateStarted: '2025-01-01',
        dateOfExpectedCompletion: '2025-03-01T00:00:00', sections: [{ id: 2, name: 'Payroll' }], percentFinished: 10,
        category: null, departments: [], hasChildren: false, isLocked: false,
      }],
      count: 1,
    });
    mocks.listTree.mockReset().mockResolvedValue({
      results: [{
        id: 9, parentId: null, level: 0, code: '25007', name: 'Old audit', description: '', state: AssignmentState.Ongoing,
        managerOwner: null, solverList: [], coworkers: [], dateStarted: '2025-01-01',
        dateOfExpectedCompletion: '2025-03-01T00:00:00', sections: [{ id: 2, name: 'Payroll' }], percentFinished: 10,
        category: null, departments: [], hasChildren: false, isLocked: false, depth: 0,
      }],
      count: 1,
      rootsTaken: 1,
      matchCount: 1,
    });
  });

  const lastRequest = () => mocks.listTree.mock.calls.at(-1)![0];

  it('lists overdue work at every level across all years, oldest deadline first', async () => {
    render_('/late', <LatePage />, '/late');

    expect(await screen.findByRole('link', { name: 'Old audit' })).toBeInTheDocument();
    expect(lastRequest()).toMatchObject({
      year: null,
      isGlobalSearch: true,
      states: [AssignmentStateFilter.Overdue],
      sortBy: ListAssignmentsSortField.DateOfExpectedCompletion,
      sortDescending: false,
    });
    expect(screen.getByText('Payroll')).toBeInTheDocument();
    expect(mocks.list).not.toHaveBeenCalled();
    expect(screen.getByRole('switch', { name: 'Flat list' })).not.toBeChecked();
    expect(screen.getByRole('button', { name: 'Collapse a level' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Expand a level' })).toBeInTheDocument();
    expect(screen.getAllByText(/1 matching/).length).toBeGreaterThan(0);
  });

  it('"Flat list" switches to the flat list', async () => {
    render_('/late', <LatePage />, '/late');
    fireEvent.click(await screen.findByRole('switch', { name: 'Flat list' }));

    await waitFor(() => expect(mocks.list).toHaveBeenCalled());
    expect(mocks.list.mock.calls.at(-1)![0]).toMatchObject({
      year: null,
      isGlobalSearch: true,
      states: [AssignmentStateFilter.Overdue],
    });
    expect(await screen.findByRole('link', { name: 'Old audit' })).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Expand a level' })).not.toBeInTheDocument();
  });

  it('segments by year with each year\'s overdue count', async () => {
    render_('/late', <LatePage />, '/late');

    expect(await screen.findByRole('radio', { name: /All years\s*5/ })).toHaveAttribute('aria-checked', 'true');
    const y2025 = await screen.findByRole('radio', { name: /2025\s*1/ });
    expect(screen.getByRole('radio', { name: /2026\s*4/ })).toBeInTheDocument();

    fireEvent.click(y2025);
    await waitFor(() => expect(lastRequest().year).toBe(2025));
    expect(within(screen.getByRole('radiogroup', { name: 'Year' })).getByRole('radio', { name: /2025/ })).toHaveAttribute('aria-checked', 'true');
  });
});
