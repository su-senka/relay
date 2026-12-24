import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen, within } from '@testing-library/react';
import { MemoryRouter } from 'react-router';
import { ThemeProvider } from '@mui/material';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { ToastProvider } from '../components/ToastProvider';
import { ColorModeContext } from '../context/colorMode';
import { DepartmentContext } from '../context/department';
import { buildTheme } from '../theme';
import { ProfilePage } from './ProfilePage';

const mocks = vi.hoisted(() => ({
  pinned: vi.fn(),
  unpin: vi.fn(),
  deputy: vi.fn(),
  markRead: vi.fn(),
  history: [] as unknown[],
  setPreference: vi.fn(),
}));

vi.mock('../api/clients/assignments', () => ({
  assignmentsApi: { pinned: mocks.pinned, unpin: mocks.unpin, pin: vi.fn() },
}));
vi.mock('../api/clients/lookups', () => ({ peopleApi: { getDeputy: mocks.deputy } }));
vi.mock('../auth/useUser', () => ({
  useUser: () => ({ data: { id: 'me', name: 'Jordan Lee', isSuperAdmin: false, claims: [{ type: 'email', value: 'eva@x.cz' }] } }),
}));
vi.mock('../hooks/useIsDepartmentAdmin', () => ({ useIsDepartmentAdmin: () => ({ data: true }) }));
vi.mock('../hooks/useProfilePhoto', () => ({ useMyPhotoVersion: () => undefined, useProfilePhotoBlob: () => ({ data: undefined }) }));
vi.mock('../hooks/useNotifications', () => ({
  useNotifications: () => ({ data: { items: mocks.history.filter((n) => !(n as { isRead: boolean }).isRead) } }),
  useFlatNotificationHistory: () => ({ items: mocks.history, isPending: false, error: null, hasNextPage: false }),
  useMarkNotificationRead: () => ({ mutate: mocks.markRead, isPending: false }),
  useMarkAllNotificationsRead: () => ({ mutate: vi.fn(), isPending: false }),
}));
vi.mock('../components/DeputyDialog', () => ({
  DeputyDialog: ({ open }: { open: boolean }) => (open ? <div role="dialog" aria-label="Deputy" /> : null),
}));

const department = { id: 1, code: 5, departmentName: 'Finance', abbreviation: 'FIN', admins: [], config: null };

function renderPage() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={client}>
      <ThemeProvider theme={buildTheme('light')}>
        <ToastProvider>
          <ColorModeContext.Provider value={{ mode: 'light', preference: 'system', setPreference: mocks.setPreference, toggle: () => {} }}>
            <MemoryRouter>
              <DepartmentContext.Provider value={{ department, setDepartment: () => {}, canChange: false, allDepartments: [department] }}>
                <ProfilePage />
              </DepartmentContext.Provider>
            </MemoryRouter>
          </ColorModeContext.Provider>
        </ToastProvider>
      </ThemeProvider>
    </QueryClientProvider>,
  );
}

describe('ProfilePage', () => {
  beforeEach(() => {
    mocks.pinned.mockReset().mockResolvedValue([{ id: 7, name: 'Café Q3' }]);
    mocks.unpin.mockReset().mockResolvedValue(undefined);
    mocks.deputy.mockReset().mockResolvedValue(null);
    mocks.markRead.mockReset();
    mocks.setPreference.mockReset();
    mocks.history = [];
  });

  it('offers the Department’s info page beside its name', () => {
    renderPage();
    expect(screen.getByRole('link', { name: 'Info' })).toHaveAttribute('href', '/profile/department');
  });

  it('opens with the person as the page heading, role and department beneath', () => {
    renderPage();
    expect(screen.getByRole('heading', { level: 1, name: 'Jordan Lee' })).toBeInTheDocument();
    expect(screen.getByText('Department admin · FIN')).toBeInTheDocument();
  });

  it('lets the person set a deputy from the profile', async () => {
    renderPage();
    expect(await screen.findByText('Not set')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Set' }));
    expect(screen.getByRole('dialog', { name: 'Deputy' })).toBeInTheDocument();
  });

  it('offers following the system as an appearance', () => {
    renderPage();
    const group = screen.getByRole('radiogroup', { name: 'Appearance' });
    expect(within(group).getByRole('radio', { name: 'Automatic' })).toBeChecked();
    fireEvent.click(within(group).getByRole('radio', { name: 'Dark' }));
    expect(mocks.setPreference).toHaveBeenCalledWith('dark');
  });

  it('links a pinned assignment and unpins it with a button beside the link, not inside it', async () => {
    renderPage();
    const link = await screen.findByRole('link', { name: 'Café Q3' });
    expect(link).toHaveAttribute('href', '/assignments/7');
    const unpin = screen.getByRole('button', { name: 'Unpin Café Q3' });
    expect(link).not.toContainElement(unpin);

    fireEvent.click(unpin);
    await vi.waitFor(() => expect(mocks.unpin).toHaveBeenCalledWith(7, 'me'));
  });

  it('says where to pin a task in a finished sentence, not ending in "⋯."', async () => {
    mocks.pinned.mockResolvedValue([]);
    renderPage();
    const hint = await screen.findByText('Pin a task on its detail page: in the More actions menu, choose Pin.');
    // The button's icon sits in the sentence for recognition only; a screen reader hears the words.
    expect(hint.querySelector('svg')).toHaveAttribute('aria-hidden', 'true');
  });

  it('makes a notification about an assignment a link that marks it read', () => {
    mocks.history = [
      { id: 1, type: 'AssignmentCreated', message: 'You were assigned a task.', assignmentId: 7, isRead: false, createdAt: '2026-10-01T08:00:00Z' },
    ];
    renderPage();
    expect(screen.getByText('1 unread')).toBeInTheDocument();
    const row = screen.getByRole('link', { name: /You were assigned a task/ });
    expect(row).toHaveAttribute('href', '/assignments/7');
    expect(row).not.toContainElement(screen.getByRole('button', { name: 'Mark as read' }));

    fireEvent.click(row);
    expect(mocks.markRead).toHaveBeenCalledWith(1);
  });
});
