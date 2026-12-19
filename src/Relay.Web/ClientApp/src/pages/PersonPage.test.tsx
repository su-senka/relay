import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router';
import { ThemeProvider } from '@mui/material';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { buildTheme } from '../theme';
import { AssignmentState } from '../api/contracts';
import type { PersonAssignmentRow, PersonOverview } from '../api/clients/people';
import { PersonPage } from './PersonPage';

const mocks = vi.hoisted(() => ({ overview: vi.fn(), assignments: vi.fn() }));

vi.mock('../api/clients/people', () => ({
  peopleApi: { overview: mocks.overview, assignments: mocks.assignments },
}));

const overview: PersonOverview = {
  person: { guid: 'g1', name: 'Sam Carter', mail: 'sam@example.com', departmentId: 7, departmentCode: '7', departmentName: 'Department seven' },
  months: 12,
  stats: {
    ongoing: 4,
    overdue: 2,
    dueSoon: 1,
    inReview: 3,
    closed: 5,
    onTimeRate: null,
    medianDaysToClose: null,
    completedPerMonth: [],
  },
  givenOutOngoing: 6,
  comparison: null,
};

function renderPage() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={client}>
      <ThemeProvider theme={buildTheme('light')}>
        <MemoryRouter initialEntries={['/people/g1']}>
          <Routes>
            <Route path="/people/:guid" element={<PersonPage />} />
          </Routes>
        </MemoryRouter>
      </ThemeProvider>
    </QueryClientProvider>,
  );
}

describe('PersonPage', () => {
  beforeEach(() => {
    mocks.overview.mockReset().mockResolvedValue(overview);
    mocks.assignments.mockReset().mockResolvedValue({
      items: [],
      totalCount: 0,
      roleCounts: { Created: 0, Responsible: 0, Solver: 0, Coworker: 0, Informed: 0 },
    });
  });

  it('makes the e-mail in the subtitle a mailto: link', async () => {
    renderPage();

    expect(await screen.findByRole('link', { name: 'sam@example.com' })).toHaveAttribute('href', 'mailto:sam@example.com');
    expect(screen.getByText(/Department 7/)).toBeInTheDocument();
  });

  it('says Ongoing, not Open, for the tiles', async () => {
    renderPage();

    expect(await screen.findByText('Issued, ongoing')).toBeInTheDocument();
    // The tile and the first status segment.
    expect(screen.getAllByText('Ongoing')).toHaveLength(2);
    expect(screen.queryByText(/^Open\b/)).not.toBeInTheDocument();
  });

  it('lists the states as everywhere else, In review included, and asks for Ongoing first', async () => {
    renderPage();

    const group = await screen.findByRole('radiogroup', { name: 'Task state' });
    expect(within(group).getAllByRole('radio').map((r) => r.textContent)).toEqual([
      'Ongoing',
      'In review',
      'Overdue',
      'Completed',
      'Canceled',
      'All',
    ]);
    await vi.waitFor(() => expect(mocks.assignments).toHaveBeenCalledWith('g1', expect.objectContaining({ status: 'Ongoing' })));

    fireEvent.click(within(group).getByRole('radio', { name: 'In review' }));
    await vi.waitFor(() => expect(mocks.assignments).toHaveBeenCalledWith('g1', expect.objectContaining({ status: 'InReview' })));
  });

  it('"Print" loads the rest in batches of 100, then prints; a partial print says so', async () => {
    const print = vi.spyOn(window, 'print').mockImplementation(() => {});
    const rows: PersonAssignmentRow[] = Array.from({ length: 230 }, (_, i) => ({
      id: i + 1, code: `726${String(i).padStart(3, '0')}`, name: `Task ${i + 1}`, state: AssignmentState.Ongoing,
      dateStarted: '2026-01-01', dateOfExpectedCompletion: '2099-01-01', dateClosed: null, percentFinished: 0,
      isLocked: false, roles: ['Solver'], canceledByAncestor: false,
    }));
    mocks.assignments.mockImplementation(async (_guid: string, { skip, take }: { skip: number; take: number }) => ({
      items: rows.slice(skip, skip + take),
      totalCount: rows.length,
      roleCounts: { Created: 0, Responsible: 0, Solver: 230, Coworker: 0, Informed: 0 },
    }));
    renderPage();
    expect(await screen.findByText('Printed 25 of 230 tasks. The Print button prints the whole list.')).toHaveClass('print-only');

    fireEvent.click(screen.getByRole('button', { name: 'Print' }));

    await waitFor(() => expect(print).toHaveBeenCalledTimes(1));
    expect(mocks.assignments.mock.calls.slice(1).map(([, p]) => [p.skip, p.take])).toEqual([[25, 100], [125, 100], [225, 100]]);
    expect(within(screen.getByRole('list', { name: "The person's tasks" })).getAllByRole('listitem')).toHaveLength(230);
    expect(screen.getByText('230 tasks')).toHaveClass('print-only');
    print.mockRestore();
  });
});
