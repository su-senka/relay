import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { ThemeProvider } from '@mui/material';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { ApiError } from '../../api/http';
import { buildTheme } from '../../theme';
import { DepartmentsAdminPanel } from './DepartmentsAdminPanel';

const mocks = vi.hoisted(() => ({
  all: vi.fn(),
  create: vi.fn(),
  update: vi.fn(),
  getDepartment: vi.fn(),
  addAdmin: vi.fn(),
  removeAdmin: vi.fn(),
}));
vi.mock('../../api/clients/departments', () => ({ departmentsApi: { all: mocks.all, create: mocks.create, update: mocks.update } }));
vi.mock('../../auth/useUser', () => ({ useUser: () => ({ data: { id: 'me', name: 'Me' } }) }));
vi.mock('../../api/clients/admin', () => ({
  departmentAdminsApi: { getDepartment: mocks.getDepartment, addAdmin: mocks.addAdmin, removeAdmin: mocks.removeAdmin },
}));
vi.mock('../../components/SinglePersonPicker', () => ({
  SinglePersonPicker: ({ label, onChange }: { label: string; onChange: (p: unknown) => void }) => (
    <button type="button" onClick={() => onChange({ guid: 'g2', displayName: 'Chris Young', username: '', email: '' })}>{label}</button>
  ),
}));

const notify = Object.assign(vi.fn(), { error: vi.fn() });

function renderPanel() {
  render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      <ThemeProvider theme={buildTheme('light')}>
        <DepartmentsAdminPanel notify={notify} />
      </ThemeProvider>
    </QueryClientProvider>,
  );
}

describe('DepartmentsAdminPanel', () => {
  beforeEach(() => {
    notify.mockReset();
    notify.error.mockReset();
    mocks.all.mockReset().mockResolvedValue([
      { id: 1, code: 1000, departmentName: 'Finance', abbreviation: 'FIN' },
      { id: 2, code: 2000, departmentName: 'Logistics', abbreviation: 'LOG' },
    ]);
    mocks.getDepartment.mockReset().mockResolvedValue({
      department: { id: 1, code: 1000, departmentName: 'Finance', abbreviation: 'FIN', admins: [{ guid: 'g1', displayName: 'Jordan Lee', email: 'jordan@example.com' }] },
    });
    mocks.addAdmin.mockReset().mockResolvedValue(undefined);
    mocks.create.mockReset();
    mocks.update.mockReset().mockResolvedValue(undefined);
  });

  it('lists each department by number, abbreviation and name, and filters them', async () => {
    renderPanel();
    expect(await screen.findByText('Finance')).toBeInTheDocument();
    expect(screen.getByText('LOG')).toBeInTheDocument();

    fireEvent.change(screen.getByRole('searchbox', { name: 'Search departments' }), { target: { value: 'log' } });
    await waitFor(() => expect(screen.queryByText('Finance')).not.toBeInTheDocument());
    expect(screen.getByText('Logistics')).toBeInTheDocument();
  });

  it('edits a department in a dialog: the code is fixed, admin changes wait for Save', async () => {
    renderPanel();
    fireEvent.click(await screen.findByRole('button', { name: 'Edit department FIN' }));
    const dialog = screen.getByRole('dialog');
    expect(await within(dialog).findByText('Jordan Lee')).toBeInTheDocument();
    expect(within(dialog).getByRole('textbox', { name: /Department number/ })).toBeDisabled();

    fireEvent.change(within(dialog).getByRole('textbox', { name: /Name/ }), { target: { value: 'Finance and Treasury' } });
    fireEvent.click(within(dialog).getByRole('button', { name: 'Remove admin Jordan Lee' }));
    fireEvent.click(within(dialog).getByRole('button', { name: 'Add admin' }));
    fireEvent.click(within(dialog).getByRole('button', { name: 'Add' }));
    expect(within(dialog).getByText('Chris Young')).toBeInTheDocument();
    expect(mocks.addAdmin).not.toHaveBeenCalled();
    expect(mocks.removeAdmin).not.toHaveBeenCalled();

    fireEvent.click(within(dialog).getByRole('button', { name: 'Save' }));
    await waitFor(() =>
      expect(mocks.update).toHaveBeenCalledWith(1, { departmentName: 'Finance and Treasury', abbreviation: 'FIN', adminGuids: ['g2'] }),
    );
    expect(notify).toHaveBeenCalledWith('Department FIN saved.');
  });

  it('drops the draft on Cancel', async () => {
    renderPanel();
    fireEvent.click(await screen.findByRole('button', { name: 'Edit department FIN' }));
    const dialog = screen.getByRole('dialog');
    fireEvent.click(await within(dialog).findByRole('button', { name: 'Remove admin Jordan Lee' }));
    fireEvent.click(within(dialog).getByRole('button', { name: 'Cancel' }));
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());

    fireEvent.click(screen.getByRole('button', { name: 'Edit department FIN' }));
    expect(await within(screen.getByRole('dialog')).findByText('Jordan Lee')).toBeInTheDocument();
    expect(mocks.update).not.toHaveBeenCalled();
  });

  it('says why a department could not be created instead of failing silently', async () => {
    mocks.create.mockRejectedValue(new ApiError(409, 'A department with this number already exists.'));
    renderPanel();
    fireEvent.click(await screen.findByRole('button', { name: 'Add department' }));
    const dialog = screen.getByRole('dialog');
    fireEvent.change(within(dialog).getByRole('textbox', { name: /Department number/ }), { target: { value: '10a00' } });
    expect(within(dialog).getByRole('textbox', { name: /Department number/ })).toHaveValue('1000');
    fireEvent.change(within(dialog).getByRole('textbox', { name: /Name/ }), { target: { value: ' Finance ' } });
    fireEvent.change(within(dialog).getByRole('textbox', { name: /Abbreviation/ }), { target: { value: 'FIN' } });
    fireEvent.click(within(dialog).getByRole('button', { name: 'Create department' }));

    await waitFor(() => expect(notify.error).toHaveBeenCalledWith('A department with this number already exists.'));
    expect(mocks.create).toHaveBeenCalledWith({ code: 1000, departmentName: 'Finance', abbreviation: 'FIN' });
  });
});
