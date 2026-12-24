import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen, within } from '@testing-library/react';
import { MemoryRouter, Route, Routes, useLocation } from 'react-router';
import { ThemeProvider } from '@mui/material';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { AssignmentState, type MyWork, type MyWorkTask } from '../api/contracts';
import { YearContext } from '../context/year';
import { buildTheme } from '../theme';
import { Landing } from './Landing';
import { MyWorkPage } from './MyWorkPage';

const mocks = vi.hoisted(() => ({ get: vi.fn(), user: vi.fn(), isAdmin: vi.fn() }));

vi.mock('../api/clients/myWork', () => ({ myWorkApi: { get: mocks.get } }));
vi.mock('../auth/useUser', () => ({ useUser: () => ({ data: mocks.user() }) }));
vi.mock('../hooks/useIsDepartmentAdmin', () => ({ useIsDepartmentAdmin: () => ({ data: mocks.isAdmin() }) }));

const task = (id: number, over: Partial<MyWorkTask> = {}): MyWorkTask => ({
  id, code: `1000 26 ${String(id).padStart(3, '0')}`, name: `Task ${id}`, state: AssignmentState.Ongoing,
  dateOfExpectedCompletion: '2099-12-31T00:00:00', percentFinished: 0, canceledByAncestor: false, ...over,
});

const anna = { guid: 'a', displayName: 'Taylor Brooks', username: '', email: '', editable: false };

const empty: MyWork = {
  inProgress: { items: [], total: 0 },
  awaitingMe: { items: [], total: 0 },
  viewed: [],
  changedByMe: [],
  activity: [],
  pinned: [],
};

function Where() {
  return <div data-testid="where">{useLocation().pathname + useLocation().search}</div>;
}

function renderAt(path: string) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={client}>
      <ThemeProvider theme={buildTheme('light')}>
        <YearContext.Provider value={{ year: 2026, setYear: () => {} }}>
          <MemoryRouter initialEntries={[path]}>
            <Routes>
              <Route path="/" element={<Landing />} />
              <Route path="/my-work" element={<MyWorkPage />} />
              <Route path="*" element={<Where />} />
            </Routes>
          </MemoryRouter>
        </YearContext.Provider>
      </ThemeProvider>
    </QueryClientProvider>,
  );
}

describe('My work ', () => {
  beforeEach(() => {
    vi.resetAllMocks();
    mocks.user.mockReturnValue({ id: 'me', isSuperAdmin: false });
    mocks.isAdmin.mockReturnValue(false);
  });

  it('lands a regular user on My work and an admin of the Department or the app on Dashboard', async () => {
    mocks.get.mockResolvedValue(empty);
    const regular = renderAt('/');
    expect(await screen.findByRole('heading', { name: 'My work' })).toBeInTheDocument();
    regular.unmount();

    mocks.isAdmin.mockReturnValue(true);
    const admin = renderAt('/');
    expect(screen.getByTestId('where')).toHaveTextContent('/dashboard');
    admin.unmount();

    mocks.isAdmin.mockReturnValue(undefined);
    mocks.user.mockReturnValue({ id: 'me', isSuperAdmin: true });
    renderAt('/');
    expect(screen.getByTestId('where')).toHaveTextContent('/dashboard');
  });

  it('shows the year it was asked for and says what each empty block is for', async () => {
    mocks.get.mockResolvedValue(empty);
    renderAt('/my-work');

    expect(await screen.findByText('2026')).toBeInTheDocument();
    expect(mocks.get).toHaveBeenCalledWith(2026);
    expect(await screen.findByText('Nothing is waiting for your review.')).toBeInTheDocument();
    expect(screen.getByText('Nobody else changed anything on your tasks.')).toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'Show all' })).not.toBeInTheDocument();
  });

  it('lists my work with its deadline and links the whole of it in Personal view', async () => {
    mocks.get.mockResolvedValue({
      ...empty,
      inProgress: { items: [task(1, { dateOfExpectedCompletion: '2020-01-01T00:00:00' }), task(2)], total: 12 },
    } satisfies MyWork);
    renderAt('/my-work');

    expect(await screen.findByText('My work in progress (12)')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Task 1' })).toHaveAttribute('href', '/assignments/1');
    expect(screen.getByText(/^1000 26 001 · .*overdue$/)).toBeInTheDocument();
    expect(screen.getByText('The first 2 of 12, by deadline.')).toBeInTheDocument();

    // Solver and Coworker, each in Ongoing and Overdue: the same set as the block.
    fireEvent.click(screen.getByRole('link', { name: 'Show all' }));
    expect(screen.getByTestId('where')).toHaveTextContent('/personal?sel=2:0,2:4,1:0,1:4');
  });

  it('switches Recent between what I opened and what I changed', async () => {
    mocks.get.mockResolvedValue({
      ...empty,
      viewed: [{ task: task(3), atUtc: new Date().toISOString() }],
      changedByMe: [{ task: task(4, { state: AssignmentState.Completed }), atUtc: new Date().toISOString() }],
    } satisfies MyWork);
    renderAt('/my-work');

    expect(await screen.findByRole('link', { name: 'Task 3' })).toBeInTheDocument();
    fireEvent.click(screen.getByRole('radio', { name: 'Edited by me' }));
    expect(screen.getByRole('link', { name: 'Task 4' })).toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'Task 3' })).not.toBeInTheDocument();
    expect(screen.getByText(/^1000 26 004 · Completed · edited /)).toBeInTheDocument();
  });

  it('says who did what on my tasks, in the history’s words, and quotes a comment', async () => {
    const now = new Date().toISOString();
    mocks.get.mockResolvedValue({
      ...empty,
      activity: [
        { task: task(5), actor: anna, atUtc: now, kinds: [], comment: 'Done & sent' },
        { task: task(6), actor: anna, atUtc: now, kinds: ['Renamed', 'DatesChanged'], comment: null },
      ],
    } satisfies MyWork);
    renderAt('/my-work');

    const activity = within(await screen.findByRole('list', { name: 'Activity' }));
    expect(activity.getByText(/^Taylor Brooks · Comment · /)).toBeInTheDocument();
    expect(activity.getByText('"Done & sent"')).toBeInTheDocument();
    expect(activity.getByText(/^Taylor Brooks · Name changed, dates changed · /)).toBeInTheDocument();
  });
});
