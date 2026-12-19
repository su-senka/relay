import { beforeEach, describe, expect, it, vi } from 'vitest';
import { render, screen } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router';
import { ThemeProvider } from '@mui/material';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { AssignmentState } from '../api/contracts';
import { ApiError } from '../api/http';
import { buildTheme } from '../theme';
import { ReportPage } from './ReportPage';

const mocks = vi.hoisted(() => ({ detail: vi.fn(), attachments: vi.fn(), changes: vi.fn() }));
vi.mock('../api/clients/assignments', () => ({ assignmentsApi: { detail: mocks.detail } }));
vi.mock('../api/clients/attachments', () => ({
  attachmentsApi: { forAssignment: mocks.attachments },
}));
vi.mock('../api/clients/changes', () => ({ changesApi: { all: mocks.changes } }));

const person = (name: string) => ({ guid: name, displayName: name, username: '', email: '' });

function assignment(over: Record<string, unknown> = {}) {
  return {
    id: 5, parentId: null, level: 0, code: '26014', name: 'Café Q3', year: 2026, state: AssignmentState.Ongoing,
    dateStarted: '2026-01-01', dateOfExpectedCompletion: '2020-01-01T00:00:00',
    percentFinished: 40, category: null, description: '<p>Work description</p>', sections: [],
    owner: person('Ada Author'), position: null,
    solverList: [person('Jordan Lee'), person('Chris Young')], createdBy: person('Ada Author'), coworkers: [], informed: [],
    dateClosed: null, departments: [], tags: [], isLocked: false, lockedAtUtc: null, lockedBy: null, rowVersion: 'AA==', canReadAttachments: true, ...over,
  };
}

function renderAt(id: number) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  render(
    <QueryClientProvider client={client}>
      <ThemeProvider theme={buildTheme('dark')}>
        <MemoryRouter initialEntries={[`/assignments/${id}/report`]}>
          <Routes>
            <Route path="/assignments/:id/report" element={<ReportPage />} />
          </Routes>
        </MemoryRouter>
      </ThemeProvider>
    </QueryClientProvider>,
  );
}

describe('ReportPage', () => {
  beforeEach(() => {
    mocks.detail.mockReset().mockResolvedValue(assignment());
    mocks.attachments.mockReset().mockResolvedValue({ attachments: [] });
    mocks.changes.mockReset().mockResolvedValue({ entries: [], hasMore: false });
  });

  it('leads with the name, lists people as text and leaves out an empty owner', async () => {
    renderAt(5);

    expect(await screen.findByRole('heading', { level: 1, name: 'Café Q3' })).toBeInTheDocument();
    expect(screen.getByText('Jordan Lee, Chris Young')).toBeInTheDocument();
    expect(screen.getByText('Ongoing, overdue')).toBeInTheDocument();
    expect(screen.queryByText('Responsible')).not.toBeInTheDocument();
    expect(screen.getByRole('link', { name: /^Task 26\s?014$/ })).toHaveAttribute('href', '/assignments/5');
    expect(screen.getByRole('button', { name: 'Print' })).toBeEnabled();
  });

  it('says so when the assignment is gone or hidden, instead of a blank page', async () => {
    mocks.detail.mockRejectedValue(new ApiError(404, 'Not found'));
    renderAt(99);

    expect(await screen.findByRole('heading', { level: 1, name: 'Task not available' })).toBeInTheDocument();
  });

  it('leaves out attachments for someone who may not read them, without asking for them', async () => {
    mocks.detail.mockResolvedValue(assignment({ canReadAttachments: false }));
    renderAt(5);

    expect(await screen.findByRole('heading', { level: 1, name: 'Café Q3' })).toBeInTheDocument();
    expect(screen.queryByText(/^Attachments/)).not.toBeInTheDocument();
    expect(mocks.attachments).not.toHaveBeenCalled();
    // A query that never runs stays "pending"; printing must not wait for it.
    expect(screen.getByRole('button', { name: 'Print' })).toBeEnabled();
  });

  it('prints every change with its details, sub-tasks by code and name, and no automatic %', async () => {
    const entry = (id: string, items: unknown[], note: string | null = null) => ({
      correlationId: id, occurredAtUtc: '2026-03-02T10:00:00Z', actor: person('Jordan Lee'), isSystemGenerated: false, note, items,
    });
    const item = (kind: string, fields: unknown[], isSystemGenerated = false) => ({ kind, isSystemGenerated, fields });
    const field = (f: string, from: string | null, to: string | null, toLabel: string | null = null) => ({ field: f, from, to, fromLabel: null, toLabel });
    mocks.changes.mockResolvedValue({
      hasMore: false,
      entries: [
        entry('a', [item('ProgressChanged', [field('PercentFinished', '40', '60')])]),
        entry('b', [item('DatesChanged', [field('DateOfExpectedCompletion', '2026-05-01T00:00:00', '2026-06-30T00:00:00')])]),
        entry('c', [item('DescriptionChanged', [field('Description', '<p>Old wording</p>', '<p>New description text</p>')])]),
        entry('d', [item('SubAssignmentCompleted', [field('SubAssignment', null, '26014001', 'Inputs')])]),
        entry('e', [item('ProgressChanged', [field('PercentFinished', '60', '80')], true)]),
      ],
    });
    renderAt(5);

    expect(await screen.findByText('History (4)')).toBeInTheDocument();
    expect(screen.getByText('40 % → 60 %')).toBeInTheDocument();
    expect(screen.getByText('1 May 2026 → 30 Jun 2026')).toBeInTheDocument();
    expect(screen.getByText('Old wording')).toBeInTheDocument();
    expect(screen.getByText('New description text')).toBeInTheDocument();
    expect(screen.getByText('Sub-task completed')).toBeInTheDocument();
    expect(screen.getByText('26 014 001 Inputs')).toBeInTheDocument();
    expect(screen.queryByText('60 % → 80 %')).not.toBeInTheDocument();
    expect(mocks.changes).toHaveBeenCalledWith(5);
  });
});
