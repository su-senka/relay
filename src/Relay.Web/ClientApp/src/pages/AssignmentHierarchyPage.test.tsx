import { describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen, within } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router';
import { ThemeProvider } from '@mui/material';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { AssignmentState, type HierarchyNode } from '../api/contracts';
import { buildTheme } from '../theme';
import { AssignmentHierarchyPage } from './AssignmentHierarchyPage';

function node(id: number, name: string, parentId: number | null, hasChildren: boolean, over: Partial<HierarchyNode> = {}): HierarchyNode {
  return {
    id, rootId: 1, parentId, level: 0, code: `2600${id}`, name, percentFinished: 40,
    dateStarted: '2026-01-01T00:00:00', dateOfExpectedCompletion: '2099-12-31T00:00:00',
    solverList: [{ displayName: 'Jordan Lee', guid: 'g' }], state: AssignmentState.Ongoing, canEdit: true, canEditTooltip: '', linkCount: 0, hasChildren, ...over,
  };
}

const nodes: Record<number, HierarchyNode> = {
  1: node(1, 'Annual plan', null, true),
  2: node(2, 'Budgeting', 1, true),
  3: node(3, 'Forecasts', 2, false),
  4: node(4, 'Logistics', 1, true),
  5: node(5, 'Warehouses', 4, false),
  6: node(6, 'Archive', 1, false, { state: AssignmentState.Completed }),
};
const children: Record<number, number[]> = { 1: [2, 4, 6], 2: [3], 4: [5] };

const mocks = vi.hoisted(() => ({ hierarchy: vi.fn(), hierarchyChildren: vi.fn() }));
vi.mock('../api/clients/assignments', () => ({ assignmentsApi: mocks }));
mocks.hierarchy.mockImplementation(async (id: number) => nodes[id]);
mocks.hierarchyChildren.mockImplementation(async (id: number) => children[id].map((c) => nodes[c]));

function renderAt(id: number) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  render(
    <QueryClientProvider client={client}>
      <ThemeProvider theme={buildTheme('light')}>
        <MemoryRouter initialEntries={[`/assignments/${id}/hierarchy`]}>
          <Routes>
            <Route path="/assignments/:id/hierarchy" element={<AssignmentHierarchyPage />} />
          </Routes>
        </MemoryRouter>
      </ThemeProvider>
    </QueryClientProvider>,
  );
}

describe('AssignmentHierarchyPage', () => {
  it('opens along the path to the assignment and marks it', async () => {
    renderAt(2);

    const current = await screen.findByRole('link', { name: 'Budgeting' });
    expect(current).toHaveAttribute('aria-current', 'page');
    // Its own children are shown; a sibling branch stays closed.
    expect(await screen.findByRole('link', { name: 'Forecasts' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Expand Logistics' })).toHaveAttribute('aria-expanded', 'false');
    expect(screen.queryByRole('link', { name: 'Warehouses' })).not.toBeInTheDocument();
    expect(screen.getByRole('link', { name: /^Task 26\s?002$/ })).toHaveAttribute('href', '/assignments/2');
  });

  it('opens and closes a branch with a labelled button', async () => {
    renderAt(2);
    fireEvent.click(await screen.findByRole('button', { name: 'Expand Logistics' }));
    expect(await screen.findByRole('link', { name: 'Warehouses' })).toBeInTheDocument();

    const collapse = screen.getByRole('button', { name: 'Collapse Annual plan' });
    expect(collapse).toHaveAttribute('aria-expanded', 'true');
    fireEvent.click(collapse);
    expect(screen.queryByRole('link', { name: 'Budgeting' })).not.toBeInTheDocument();
  });

  const level = (name: string) => screen.findByRole('group', { name: `Sort and filter: ${name}` });
  const childNames = (name: string) =>
    within(screen.getByRole('list', { name: `Sub-tasks: ${name}` }))
      .getAllByRole('link')
      .map((a) => a.textContent);

  it('gives each opened level with two or more sub-tasks its own order, Number ↑ by default', async () => {
    renderAt(2);
    await level('Annual plan');
    await screen.findByRole('link', { name: 'Forecasts' });
    expect(childNames('Annual plan')).toEqual(['Budgeting', 'Forecasts', 'Logistics', 'Archive']);
    // Budgeting has one sub-task: nothing to sort.
    expect(screen.queryByRole('group', { name: 'Sort and filter: Budgeting' })).not.toBeInTheDocument();

    fireEvent.click(within(await level('Annual plan')).getByRole('button', { name: 'Ascending' }));
    expect(childNames('Annual plan')).toEqual(['Archive', 'Logistics', 'Budgeting', 'Forecasts']);
  });

  it('filters a level by State, keeps the path to the task (marked) and offers a reset', async () => {
    renderAt(2);
    const controls = within(await level('Annual plan'));
    fireEvent.click(controls.getByRole('button', { name: 'Filter' }));
    fireEvent.click(controls.getByRole('button', { name: /Completed/ }));

    expect(controls.getByRole('button', { name: 'Filter (1)' })).toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'Logistics' })).not.toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Archive' })).toBeInTheDocument();
    // Budgeting is the task the page is about: still there, and says why.
    expect(screen.getByRole('link', { name: 'Budgeting' }).parentElement).toHaveTextContent(/outside the filter/);

    fireEvent.click(controls.getByRole('button', { name: 'Clear filter' }));
    expect(screen.getByRole('link', { name: 'Logistics' })).toBeInTheDocument();
  });

  it('says so when nothing on a level matches', async () => {
    renderAt(1);
    const controls = within(await level('Annual plan'));
    fireEvent.click(controls.getByRole('button', { name: 'Filter' }));
    fireEvent.change(controls.getByLabelText('Name or number'), { target: { value: 'nothing like it' } });

    expect(screen.getByText('No sub-task matches the filter.')).toBeInTheDocument();
    fireEvent.click(screen.getAllByRole('button', { name: 'Clear filter' }).at(-1)!);
    expect(screen.getByRole('link', { name: 'Logistics' })).toBeInTheDocument();
  });
});
