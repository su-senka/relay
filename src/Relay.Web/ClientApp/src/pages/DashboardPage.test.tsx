import { beforeEach, describe, expect, it, vi } from 'vitest';
import { render, screen, within } from '@testing-library/react';
import { MemoryRouter } from 'react-router';
import { ThemeProvider } from '@mui/material';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { buildTheme } from '../theme';
import { DepartmentContext } from '../context/department';
import { ListAssignmentsSortField } from '../api/contracts';
import { defaultSort } from './assignments/listView';
import { DashboardPage } from './DashboardPage';

const mocks = vi.hoisted(() => ({
  personalCounts: vi.fn(),
  list: vi.fn(),
  stateCounts: vi.fn(),
  completionTrend: vi.fn(),
  statistics: vi.fn(),
}));

vi.mock('../api/clients/assignments', () => ({
  assignmentsApi: {
    personalCounts: mocks.personalCounts,
    list: mocks.list,
    stateCounts: mocks.stateCounts,
    completionTrend: mocks.completionTrend,
  },
}));
vi.mock('../api/clients/sections', () => ({ sectionsApi: { statistics: mocks.statistics } }));

const person = (displayName: string) => ({ displayName, guid: displayName, username: '', email: '' });

const attentionRows = [
  { id: 41, code: '24001', name: 'Status report', state: 0, dateOfExpectedCompletion: '2020-01-01T00:00:00Z', solverList: [person('Sam Carter')] },
  {
    id: 42,
    code: '24002001',
    name: 'Café',
    state: 0,
    dateOfExpectedCompletion: '2020-02-01T00:00:00Z',
    solverList: [person('Casey Hill'), person('Drew Walker')],
  },
];

const department = { id: 7, code: 7, departmentName: 'Department seven', abbreviation: 'DS7', admins: [], config: null };

function renderDashboard() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={client}>
      <ThemeProvider theme={buildTheme('light')}>
        <MemoryRouter>
          <DepartmentContext.Provider value={{ department, setDepartment: () => {}, canChange: false, allDepartments: [department] }}>
            <DashboardPage />
          </DepartmentContext.Provider>
        </MemoryRouter>
      </ThemeProvider>
    </QueryClientProvider>,
  );
}

describe('DashboardPage', () => {
  beforeEach(() => {
    mocks.personalCounts.mockResolvedValue({
      totalCount: 9,
      totalOngoing: 3,
      totalInReview: 1,
      totalOverdue: 1,
      totalCompleted: 2,
      totalCanceled: 2,
    });
    // "Needs attention" is the "Overdue tasks" list (ten rows); "State tasks" asks the plain
    // list for its top-level count only (one row).
    mocks.list.mockReset().mockImplementation(async (r: { take: number }) =>
      r.take === 1 ? { count: 9, results: attentionRows.slice(0, 1) } : { count: 12, results: attentionRows },
    );
    // "State tasks": the bars, every level.
    mocks.stateCounts.mockReset().mockResolvedValue({ total: 20, ongoing: 6, inReview: 2, overdue: 3, completed: 7, canceled: 2 });
    mocks.completionTrend.mockResolvedValue({ months: [{ month: 1, completed: 2, created: 5 }] });
    mocks.statistics.mockResolvedValue({ sectionList: [] });
  });

  it('opens each overdue assignment through a real link, so the keyboard can reach it', async () => {
    renderDashboard();

    const link = await screen.findByRole('link', { name: /Status report/ });
    expect(link).toHaveAttribute('href', '/assignments/41');
  });

  it('is "Overdue tasks" for the dashboard year: same request, same number, links there', async () => {
    renderDashboard();

    const card = (await screen.findByText('Needs attention')).closest<HTMLElement>('.MuiPaper-root')!;
    expect(await within(card).findByText('12')).toBeInTheDocument();

    const request = mocks.list.mock.calls.map(([r]) => r).find((r) => r.take === 10);
    expect(request).toMatchObject({ isGlobalSearch: true, states: [4], departmentId: 7, skip: 0, sortBy: ListAssignmentsSortField.DateOfExpectedCompletion, sortDescending: false });
    expect(within(card).getByRole('link', { name: 'Show all' })).toHaveAttribute('href', `/late?y=${request.year}`);
    expect(within(card).getAllByText(/overdue$/)).toHaveLength(2); // days late, one per row
  });

  it('names the Solver of each row, the first one and how many more', async () => {
    renderDashboard();

    const card = (await screen.findByText('Needs attention')).closest<HTMLElement>('.MuiPaper-root')!;
    expect(await within(card).findByText('Sam Carter')).toBeInTheDocument();
    expect(within(card).getByText('Casey Hill +1')).toHaveAttribute('title', 'Solver: Casey Hill, Drew Walker');
  });

  it('My tasks: every state in the status order, then Total, and the parts add up to it', async () => {
    renderDashboard();

    const personal = (await screen.findByText('My tasks')).closest<HTMLElement>('.MuiPaper-root')!;
    await within(personal).findByRole('button', { name: 'Ongoing 3' });
    const names = within(personal).getAllByRole('button').map((b) => b.textContent);
    expect(names).toEqual(['Ongoing3', 'In review1', 'Overdue1', 'Completed2', 'Canceled2', 'Total9']);

    const parts = names.slice(0, 5).reduce((sum, n) => sum + Number(n!.replace(/\D/g, '')), 0);
    expect(parts).toBe(9);
  });

  it('names each state once, with the same words in the personal tiles and the status bars', async () => {
    renderDashboard();

    const card = (title: string) => screen.getByText(title).closest<HTMLElement>('.MuiPaper-root')!;
    const personal = card('My tasks');
    const status = card('Task state');

    for (const label of ['Ongoing', 'Overdue', 'Completed']) {
      expect(await within(personal).findByText(label)).toBeInTheDocument();
      expect(await within(status).findByText(label)).toBeInTheDocument();
    }
  });

  it('Task state: bars count every level, the line above counts top-level tasks in every state', async () => {
    renderDashboard();

    const status = (await screen.findByText('Task state')).closest<HTMLElement>('.MuiPaper-root')!;
    const line = await within(status).findByRole('link', { name: /9 top-level tasks/ });
    expect(line).toHaveAttribute('href', `/assignments?sb=${defaultSort}`);

    for (const [label, count] of [['Ongoing', 6], ['In review', 2], ['Overdue', 3], ['Completed', 7], ['Canceled', 2]] as const) {
      const bar = within(status).getByText(label).closest<HTMLElement>('button, [role="button"]')!;
      expect(within(bar).getByText(String(count))).toBeInTheDocument();
    }

    expect(mocks.stateCounts).toHaveBeenCalledTimes(1);
    // The bars ask for every level; counts follow the request's levels like the list does.
    expect(mocks.stateCounts.mock.calls[0][0]).toMatchObject({ states: [], includeSubAssignments: true });
    const topLevel = mocks.list.mock.calls.map(([r]) => r).find((r) => r.take === 1);
    expect(topLevel).toMatchObject({ isGlobalSearch: false, includeSubAssignments: false, states: [] });
  });

  it('counts the sections with the plural', async () => {
    mocks.statistics.mockResolvedValue({
      sectionList: [1, 2].map((id) => ({ id, name: `Department ${id}`, totalAssignments: 4, totalCompletedCount: 2, totalLateCount: 0 })),
    });
    renderDashboard();

    expect(await screen.findByText(/^2 sections · \d{4}$/)).toBeInTheDocument();
  });

  it('shows an all-clear with a next step, not a zero, when nothing is overdue', async () => {
    mocks.list.mockResolvedValue({ count: 0, results: [] });
    renderDashboard();

    expect(await screen.findByText('All on time')).toBeInTheDocument();
    expect(screen.getByText('No task in DS7 is overdue.')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Show ongoing tasks' })).toHaveAttribute('href', '/assignments?s=0');
    expect(screen.queryByText('Show all')).not.toBeInTheDocument();
  });
});
