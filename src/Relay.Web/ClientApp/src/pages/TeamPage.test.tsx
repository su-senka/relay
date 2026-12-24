import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { ThemeProvider } from '@mui/material';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { MemoryRouter, Route, Routes, useLocation } from 'react-router';
import type { Team, TeamMember, PersonRef } from '../api/contracts';
import { ApiError } from '../api/http';
import { ToastProvider } from '../components/ToastProvider';
import { buildTheme } from '../theme';
import { TeamsPanel } from './admin/TeamsPanel';
import { TeamPage } from './TeamPage';

const mocks = vi.hoisted(() => ({ forDepartment: vi.fn(), get: vi.fn(), create: vi.fn(), update: vi.fn(), remove: vi.fn() }));

vi.mock('../api/clients/teams', () => ({ teamsApi: mocks }));
vi.mock('../context/year', () => ({ useSelectedYear: () => ({ year: 2026 }) }));
// The picker searches the directory; here it hands over the people the test names.
vi.mock('../components/PersonPicker', () => ({
  PersonPicker: ({ label, value, onChange }: { label: string; value: PersonRef[]; onChange: (p: PersonRef[]) => void }) => (
    <div>
      <span>
        {label}: {value.map((p) => p.displayName).join(', ')}
      </span>
      <button type="button" onClick={() => onChange([...value, person('New Member')])}>
        Add New Member
      </button>
      <button type="button" onClick={() => onChange(value.slice(1))}>
        Remove first
      </button>
    </div>
  ),
}));

const person = (name: string): TeamMember['person'] => ({ guid: `g-${name}`, displayName: name, username: '', email: '', editable: false });

const baf = (over: Partial<Team> = {}): Team => ({
  id: 7,
  departmentId: 2,
  departmentCode: 1000,
  departmentAbbreviation: 'FIN',
  name: 'Facilities',
  description: 'Security',
  memberCount: 2,
  canManage: false,
  members: [
    { person: person('Taylor Brooks'), open: 3, overdue: 1 },
    { person: person('Pat Miller'), open: 0, overdue: 0 },
  ],
  ...over,
});

function Where() {
  const l = useLocation();
  return <div data-testid="where">{l.pathname + l.search}</div>;
}

function renderAt(path: string) {
  return render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      <ThemeProvider theme={buildTheme('light')}>
        <ToastProvider>
          <MemoryRouter initialEntries={[path]}>
            <Routes>
              <Route path="/teams/:id" element={<TeamPage />} />
              <Route path="/admin" element={<TeamsPanel departmentId={2} />} />
              <Route path="*" element={<Where />} />
            </Routes>
          </MemoryRouter>
        </ToastProvider>
      </ThemeProvider>
    </QueryClientProvider>,
  );
}

describe('Teams', () => {
  beforeEach(() => {
    vi.resetAllMocks();
    mocks.get.mockResolvedValue(baf());
    mocks.forDepartment.mockResolvedValue([{ id: 7, departmentId: 2, departmentCode: 1000, departmentAbbreviation: 'FIN', name: 'Facilities', description: 'Security', memberCount: 2 }]);
    mocks.create.mockResolvedValue({ id: 9 });
    mocks.update.mockResolvedValue(undefined);
    mocks.remove.mockResolvedValue(undefined);
  });

  it('shows the members with their open work, the overdue part only when there is some, and links the team’s tasks', async () => {
    renderAt('/teams/7');

    expect(await screen.findByRole('heading', { level: 1, name: 'Facilities' })).toBeInTheDocument();
    expect(mocks.get).toHaveBeenCalledWith(7, 2026);
    expect(screen.getByText('Team of FIN · Security')).toBeInTheDocument();
    const members = within(screen.getByRole('list', { name: 'Members' }));
    // Each count is there twice, beside the name and under it; CSS shows one per width (jsdom shows both).
    expect(members.getAllByText('1 overdue')).toHaveLength(2);
    expect(members.getAllByText('nothing in progress')).toHaveLength(2);
    // A reader sees names, not links to person pages they may not open, and no Edit.
    expect(members.queryByRole('link')).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Edit' })).not.toBeInTheDocument();

    fireEvent.click(screen.getByRole('link', { name: 'Team tasks' }));
    expect(screen.getByTestId('where')).toHaveTextContent('/assignments?grp=7');
  });

  it('says a team the caller may not see is not found', async () => {
    mocks.get.mockRejectedValue(new ApiError(404, 'Not found'));
    renderAt('/teams/7');
    expect(await screen.findByText('Team not found')).toBeInTheDocument();
  });

  it('lets an admin change the members in the same save as the name', async () => {
    mocks.get.mockResolvedValue(baf({ canManage: true }));
    renderAt('/teams/7');

    fireEvent.click(await screen.findByRole('button', { name: 'Edit' }));
    const dialog = within(await screen.findByRole('dialog', { name: 'Edit team' }));
    fireEvent.change(dialog.getByRole('textbox', { name: 'Team name' }), { target: { value: ' Facilities 2 ' } });
    fireEvent.click(dialog.getByRole('button', { name: 'Remove first' }));
    fireEvent.click(dialog.getByRole('button', { name: 'Add New Member' }));
    fireEvent.click(dialog.getByRole('button', { name: 'Save' }));

    await waitFor(() => expect(mocks.update).toHaveBeenCalledWith(7, 'Facilities 2', 'Security', ['g-Pat Miller', 'g-New Member']));
    expect(await screen.findByText('Team Facilities 2 saved.')).toBeInTheDocument();
  });

  it('creates a team with its members from Admin and deletes one after asking', async () => {
    renderAt('/admin');

    expect(await screen.findByRole('button', { name: 'Edit team Facilities' })).toHaveTextContent('2 members · Security');
    fireEvent.click(screen.getByRole('button', { name: 'New team' }));
    const create = within(await screen.findByRole('dialog', { name: 'New team' }));
    expect(create.getByRole('button', { name: 'Create' })).toBeDisabled();
    fireEvent.change(create.getByRole('textbox', { name: 'Team name' }), { target: { value: 'Support desk' } });
    fireEvent.click(create.getByRole('button', { name: 'Add New Member' }));
    fireEvent.click(create.getByRole('button', { name: 'Create' }));
    await waitFor(() => expect(mocks.create).toHaveBeenCalledWith(2, 'Support desk', null, ['g-New Member']));

    fireEvent.click(await screen.findByRole('button', { name: 'Edit team Facilities' }));
    const edit = within(await screen.findByRole('dialog', { name: 'Edit team' }));
    // The dialog edits the team as it is now: it waits for it before anything can be pressed.
    expect(await edit.findByDisplayValue('Facilities')).toBeInTheDocument();
    expect(edit.getByText('Members: Taylor Brooks, Pat Miller')).toBeInTheDocument();
    fireEvent.click(edit.getByRole('button', { name: 'Delete team' }));
    expect(await screen.findByText(/Tasks its members were added to stay as they are\./)).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Delete' }));
    await waitFor(() => expect(mocks.remove).toHaveBeenCalledWith(7));
  });
});
