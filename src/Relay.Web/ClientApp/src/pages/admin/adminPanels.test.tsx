import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { ThemeProvider } from '@mui/material';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { TransferNoticeKind } from '../../api/contracts';
import { buildTheme } from '../../theme';
import { SectionsPanel } from './SectionsPanel';
import { ReservationsPanel } from './ReservationsPanel';
import { TransferPanel } from './TransferPanel';
import { DepartmentAdmins } from './DepartmentAdmins';

const mocks = vi.hoisted(() => ({
  sections: vi.fn(),
  hasAssignments: vi.fn(),
  removeSection: vi.fn(),
  reservations: vi.fn(),
  updateReservation: vi.fn(),
  removeReservation: vi.fn(),
  primaryBase: vi.fn(),
  subordinates: vi.fn(),
  transfer: vi.fn(),
  getDepartment: vi.fn(),
}));

vi.mock('../../api/clients/lookups', () => ({ sectionsLookupApi: { forDepartment: mocks.sections } }));
vi.mock('../../api/clients/admin', () => ({
  sectionsAdminApi: { hasAssignments: mocks.hasAssignments, remove: mocks.removeSection, create: vi.fn(), update: vi.fn() },
  reservationsApi: { list: mocks.reservations, create: vi.fn(), update: mocks.updateReservation, remove: mocks.removeReservation },
  departmentAdminsApi: { getDepartment: mocks.getDepartment, addAdmin: vi.fn(), removeAdmin: vi.fn() },
}));
vi.mock('../../api/clients/assignments', () => ({
  assignmentsApi: { primaryBase: mocks.primaryBase, subordinates: mocks.subordinates, transfer: mocks.transfer },
}));
vi.mock('../../auth/useUser', () => ({ useUser: () => ({ data: { id: 'me', name: 'Me' } }) }));
vi.mock('../../context/year', () => ({ useSelectedYear: () => ({ year: 2026 }) }));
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
});

describe('SectionsPanel', () => {
  beforeEach(() => {
    mocks.sections.mockReset().mockResolvedValue([{ id: 4, name: 'Service Desk' }]);
    mocks.removeSection.mockReset().mockResolvedValue(undefined);
  });

  it('edits from the row, and refuses to delete a section that has assignments', async () => {
    mocks.hasAssignments.mockResolvedValue(true);
    renderIn(<SectionsPanel departmentId={1} notify={notify} />);
    fireEvent.click(await screen.findByRole('button', { name: 'Edit section Service Desk' }));
    fireEvent.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Delete section' }));

    await waitFor(() => expect(notify.error).toHaveBeenCalledWith("Can't delete section Service Desk: tasks are assigned to it."));
    expect(mocks.removeSection).not.toHaveBeenCalled();
  });

  it('asks before deleting an unused section', async () => {
    mocks.hasAssignments.mockResolvedValue(false);
    renderIn(<SectionsPanel departmentId={1} notify={notify} />);
    fireEvent.click(await screen.findByRole('button', { name: 'Edit section Service Desk' }));
    fireEvent.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Delete section' }));
    fireEvent.click(await screen.findByRole('button', { name: 'Delete' }));

    await waitFor(() => expect(mocks.removeSection).toHaveBeenCalledWith(4));
    expect(notify).toHaveBeenCalledWith('Section Service Desk deleted.');
  });
});

describe('ReservationsPanel', () => {
  beforeEach(() => {
    mocks.reservations.mockReset().mockResolvedValue([
      { guid: 'a', number: 7, departmentId: 1, year: 2026, owner: { guid: 'e', displayName: 'Jordan Lee' }, note: '', assignmentId: null, assignmentName: '' },
      { guid: 'b', number: 12, departmentId: 1, year: 2026, owner: { guid: 'j', displayName: 'Chris Young' }, note: 'review', assignmentId: 9, assignmentName: 'Café' },
    ]);
    mocks.updateReservation.mockReset().mockResolvedValue(undefined);
    mocks.removeReservation.mockReset().mockResolvedValue(undefined);
  });

  it('shows the number padded and what took it', async () => {
    renderIn(<ReservationsPanel departmentId={1} notify={notify} />);

    expect(await screen.findByText('007')).toBeInTheDocument();
    expect(screen.getByText('Used: Café · review')).toBeInTheDocument();
    expect(screen.getByRole('radiogroup', { name: 'Year' })).toBeInTheDocument();
  });

  it('edits a free one, and cancels it from its dialog after asking', async () => {
    renderIn(<ReservationsPanel departmentId={1} notify={notify} />);
    fireEvent.click(await screen.findByRole('button', { name: 'Edit reservation of 007' }));
    const dialog = screen.getByRole('dialog');
    fireEvent.change(within(dialog).getByLabelText('Note'), { target: { value: 'for review' } });
    fireEvent.click(within(dialog).getByRole('button', { name: 'Save' }));
    await waitFor(() => expect(mocks.updateReservation).toHaveBeenCalledWith('a', { ownerGuid: 'e', note: 'for review' }));

    fireEvent.click(await screen.findByRole('button', { name: 'Edit reservation of 007' }));
    fireEvent.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Cancel reservation' }));
    fireEvent.click(await screen.findByRole('button', { name: 'Cancel reservation' }));
    await waitFor(() => expect(mocks.removeReservation).toHaveBeenCalledWith('a'));
  });

  it('opens a used one read-only, with no way to cancel it', async () => {
    renderIn(<ReservationsPanel departmentId={1} notify={notify} />);
    fireEvent.click(await screen.findByRole('button', { name: 'Edit reservation of 012' }));
    const dialog = screen.getByRole('dialog');

    expect(within(dialog).getByText(/Task Café already uses the number/)).toBeInTheDocument();
    expect(within(dialog).getByRole('button', { name: 'Save' })).toBeDisabled();
    expect(within(dialog).queryByRole('button', { name: 'Cancel reservation' })).not.toBeInTheDocument();
  });
});

describe('TransferPanel', () => {
  const answer = (notices: unknown[] = []) =>
    mocks.transfer
      .mockReset()
      .mockImplementation((_request: unknown, force: boolean) => Promise.resolve({ executed: force, notices, transferred: [] }));

  it('picks an assignment, checks, confirms, and reports the move with plurals', async () => {
    mocks.primaryBase.mockReset().mockResolvedValue([
      { id: 1, code: '26001', name: 'Annual plan', isTransfered: false },
      { id: 2, code: '26002', name: 'Audit', isTransfered: true },
    ]);
    mocks.subordinates.mockReset().mockResolvedValue([]);
    answer();
    renderIn(<TransferPanel departmentId={1} notify={notify} />);

    fireEvent.click(await screen.findByRole('button', { name: 'Pick Annual plan to move' }));
    fireEvent.click(await screen.findByRole('button', { name: 'Move 1 task to 2027' }));

    // A check first: without `force` the server only reports. Then the confirmation, then the move.
    const confirm = await screen.findByRole('dialog', { name: 'Move 1 task to 2027?' });
    expect(mocks.transfer.mock.calls.map((c) => c[1])).toEqual([false]);
    fireEvent.click(within(confirm).getByRole('button', { name: 'Move' }));

    await waitFor(() => expect(mocks.transfer).toHaveBeenCalledTimes(2));
    expect(mocks.transfer.mock.calls[1][1]).toBe(true);
    await waitFor(() => expect(notify).toHaveBeenCalledWith('1 task moved to 2027.'));
    expect(screen.getByText('Already moved (1)')).toBeInTheDocument();
  });

  it('says before the move which numbers change; nothing is overwritten', async () => {
    mocks.primaryBase.mockReset().mockResolvedValue([{ id: 1, code: '1000 26 013', name: 'Annual plan', isTransfered: false }]);
    mocks.subordinates.mockReset().mockResolvedValue([]);
    answer([
      { originId: 1, originCode: '1000 26 013', code: '1000 27 045', kind: TransferNoticeKind.Renumbered },
      { originId: 1, originCode: '1000 26 013 001', code: '1000 27 045 001', kind: TransferNoticeKind.Renumbered },
    ]);
    renderIn(<TransferPanel departmentId={1} notify={notify} />);

    fireEvent.click(await screen.findByRole('button', { name: 'Pick Annual plan to move' }));
    fireEvent.click(await screen.findByRole('button', { name: 'Move 1 task to 2027' }));

    const confirm = await screen.findByRole('dialog', { name: 'Move 1 task to 2027?' });
    expect(confirm).toHaveTextContent('In 2027 these numbers already belong to other tasks, so the moved ones get new numbers:');
    expect(confirm).toHaveTextContent('1000 26 013 → 1000 27 045');
    expect(confirm).toHaveTextContent('1000 26 013 001 → 1000 27 045 001');
    expect(within(confirm).queryByRole('button', { name: /Overwrite/ })).not.toBeInTheDocument();
  });

  it('offers the sub-tasks unchecked, with a search and "Select all" over what it shows', async () => {
    mocks.primaryBase.mockReset().mockResolvedValue([{ id: 1, code: '26001', name: 'Annual plan', isTransfered: false }]);
    mocks.subordinates.mockReset().mockResolvedValue([
      { id: 11, code: '26001001', name: 'Café', isTransfered: false },
      { id: 12, code: '26001002', name: 'Stock audit', isTransfered: false },
      { id: 13, code: '26001003', name: 'Audit kasy', isTransfered: false },
    ]);
    answer();
    renderIn(<TransferPanel departmentId={1} notify={notify} />);

    fireEvent.click(await screen.findByRole('button', { name: 'Pick Annual plan to move' }));
    const picker = await screen.findByRole('dialog', { name: 'Move the sub-tasks too?' });
    for (const box of within(picker).getAllByRole('checkbox')) expect(box).not.toBeChecked();

    fireEvent.change(within(picker).getByRole('searchbox', { name: 'Search sub-tasks' }), { target: { value: 'audit' } });
    await waitFor(() => expect(within(picker).queryByLabelText(/Café/)).not.toBeInTheDocument());
    fireEvent.click(within(picker).getByRole('checkbox', { name: /^Select all/ }));
    expect(within(picker).getByLabelText(/Stock audit/)).toBeChecked();
    expect(within(picker).getByLabelText(/Audit kasy/)).toBeChecked();

    // With the search cleared, only some are checked.
    fireEvent.change(within(picker).getByRole('searchbox', { name: 'Search sub-tasks' }), { target: { value: '' } });
    expect(await within(picker).findByLabelText(/Café/)).not.toBeChecked();
    expect(within(picker).getByRole('checkbox', { name: /^Select all/ })).toHaveAttribute('data-indeterminate', 'true');

    fireEvent.click(within(picker).getByRole('button', { name: 'Add to transfer' }));
    expect(await screen.findByText('+ 2 sub-tasks')).toBeInTheDocument();
    // The picker fades out first; until then the page behind it is hidden.
    fireEvent.click(await screen.findByRole('button', { name: 'Move 1 task to 2027' }));
    await waitFor(() => expect(mocks.transfer).toHaveBeenCalled());
    expect(mocks.transfer.mock.calls[0][0].assTransferData[0].childrenToTransfer.map((c: { id: number }) => c.id)).toEqual([12, 13]);
  });

  it('moves sub-tasks left behind later, each under its moved parent', async () => {
    mocks.primaryBase.mockReset().mockResolvedValue([{ id: 2, code: '26002', name: 'Audit', isTransfered: true }]);
    mocks.subordinates.mockReset().mockResolvedValue([
      { id: 21, code: '26002001', name: 'Already there', isTransfered: true },
      { id: 22, code: '26002002', name: 'Left behind', isTransfered: false },
    ]);
    answer();
    renderIn(<TransferPanel departmentId={1} notify={notify} />);

    fireEvent.click(await screen.findByRole('button', { name: 'Move the sub-tasks of Audit' }));
    const picker = await screen.findByRole('dialog', { name: 'Move the sub-tasks too?' });
    // Only what is still in this year.
    expect(within(picker).queryByLabelText(/Already there/)).not.toBeInTheDocument();
    fireEvent.click(within(picker).getByLabelText(/Left behind/));
    fireEvent.click(within(picker).getByRole('button', { name: 'Add to transfer' }));

    fireEvent.click(await screen.findByRole('button', { name: 'Move 1 task to 2027' }));
    await waitFor(() => expect(mocks.transfer).toHaveBeenCalled());
    expect(mocks.transfer.mock.calls[0][0].assTransferData).toEqual([{ id: 22, reservations: [], childrenToTransfer: [] }]);
  });
});

describe('DepartmentAdmins', () => {
  it('warns that removing yourself costs you access', async () => {
    mocks.getDepartment.mockReset().mockResolvedValue({ department: { admins: [{ guid: 'me', displayName: 'Me', email: '' }] } });
    renderIn(<DepartmentAdmins department={{ id: 1, code: 1000, abbreviation: 'FIN' }} notify={notify} />);
    fireEvent.click(await screen.findByRole('button', { name: 'Remove' }));
    expect(screen.getByText("You'll stop administering FIN and lose access to its admin pages.")).toBeInTheDocument();
  });
});
