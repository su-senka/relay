import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { ThemeProvider } from '@mui/material';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { buildTheme } from '../../theme';
import { CategoriesPanel } from './CategoriesPanel';
import { PositionsPanel } from './PositionsPanel';

const mocks = vi.hoisted(() => ({
  categories: vi.fn(),
  functions: vi.fn(),
  catUsed: vi.fn(),
  catRemove: vi.fn(),
  fnUsed: vi.fn(),
  fnRemove: vi.fn(),
}));

vi.mock('../../api/clients/lookups', () => ({
  categoriesApi: { forDepartment: mocks.categories },
  positionsApi: { forDepartment: mocks.functions },
}));
vi.mock('../../api/clients/admin', () => ({
  categoriesAdminApi: { add: vi.fn(), update: vi.fn(), hasAssignments: mocks.catUsed, remove: mocks.catRemove },
  positionsAdminApi: { add: vi.fn(), update: vi.fn(), hasAssignments: mocks.fnUsed, remove: mocks.fnRemove },
}));
vi.mock('../../components/SinglePersonPicker', () => ({ SinglePersonPicker: () => null }));

const notify = Object.assign(vi.fn(), { error: vi.fn() });

function renderIn(node: React.ReactNode) {
  render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      <ThemeProvider theme={buildTheme('light')}>{node}</ThemeProvider>
    </QueryClientProvider>,
  );
}

beforeEach(() => {
  notify.mockReset();
  notify.error.mockReset();
  mocks.categories.mockReset().mockResolvedValue([{ id: 7, name: 'Budgeting' }]);
  mocks.functions.mockReset().mockResolvedValue([{ id: 9, abbreviation: 'CFO', positionName: 'Chief Financial Officer', manager: null }]);
  mocks.catRemove.mockReset().mockResolvedValue(undefined);
  mocks.fnRemove.mockReset().mockResolvedValue(undefined);
});

describe('CategoriesPanel delete', () => {
  it('refuses a category that tasks use', async () => {
    mocks.catUsed.mockResolvedValue(true);
    renderIn(<CategoriesPanel departmentId={1} notify={notify} />);
    fireEvent.click(await screen.findByRole('button', { name: 'Edit category Budgeting' }));
    fireEvent.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Delete category' }));

    await waitFor(() => expect(notify.error).toHaveBeenCalledWith("Can't delete category Budgeting: tasks are assigned to it."));
    expect(mocks.catRemove).not.toHaveBeenCalled();
  });

  it('asks before deleting an unused one', async () => {
    mocks.catUsed.mockResolvedValue(false);
    renderIn(<CategoriesPanel departmentId={1} notify={notify} />);
    fireEvent.click(await screen.findByRole('button', { name: 'Edit category Budgeting' }));
    fireEvent.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Delete category' }));
    fireEvent.click(await screen.findByRole('button', { name: 'Delete' }));

    await waitFor(() => expect(mocks.catRemove).toHaveBeenCalledWith(7));
    expect(notify).toHaveBeenCalledWith('Category Budgeting deleted.');
  });
});

describe('PositionsPanel delete', () => {
  it('refuses a position that tasks use', async () => {
    mocks.fnUsed.mockResolvedValue(true);
    renderIn(<PositionsPanel departmentId={1} notify={notify} />);
    fireEvent.click(await screen.findByRole('button', { name: 'Edit position CFO' }));
    fireEvent.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Delete position' }));

    await waitFor(() => expect(notify.error).toHaveBeenCalledWith("Can't delete position CFO: tasks are assigned to it."));
    expect(mocks.fnRemove).not.toHaveBeenCalled();
  });

  it('asks before deleting an unused one', async () => {
    mocks.fnUsed.mockResolvedValue(false);
    renderIn(<PositionsPanel departmentId={1} notify={notify} />);
    fireEvent.click(await screen.findByRole('button', { name: 'Edit position CFO' }));
    fireEvent.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Delete position' }));
    fireEvent.click(await screen.findByRole('button', { name: 'Delete' }));

    await waitFor(() => expect(mocks.fnRemove).toHaveBeenCalledWith(9));
    expect(notify).toHaveBeenCalledWith('Position CFO deleted.');
  });
});
