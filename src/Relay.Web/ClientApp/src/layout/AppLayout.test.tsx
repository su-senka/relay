import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router';
import { ThemeProvider } from '@mui/material';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { buildTheme } from '../theme';
import { DepartmentContext } from '../context/department';
import { AppLayout } from './AppLayout';

const mocks = vi.hoisted(() => ({
  user: { name: 'Sam Carter', id: 'guid-1', department: 5, isSuperAdmin: false, roles: ['r'], claims: [], environment: 'Production', supportUrl: null as string | null },
  pinned: vi.fn(),
  manualExists: false,
}));

vi.mock('../auth/useUser', () => ({ useUser: () => ({ data: mocks.user }), logout: vi.fn() }));
vi.mock('../api/clients/assignments', () => ({ assignmentsApi: { pinned: mocks.pinned } }));
vi.mock('../api/clients/lookups', () => ({ peopleApi: { getDeputy: vi.fn().mockResolvedValue(null) } }));
vi.mock('../hooks/useIsDepartmentAdmin', () => ({ useIsDepartmentAdmin: () => ({ data: false }) }));
vi.mock('../hooks/useManualInfo', () => ({ useManualInfo: () => ({ data: { exists: mocks.manualExists } }) }));
vi.mock('../hooks/useProfilePhoto', () => ({ useMyPhotoVersion: () => 0 }));
vi.mock('../components/UserAvatar', () => ({ UserAvatar: () => null }));
vi.mock('../components/NotificationsMenu', () => ({ NotificationsMenu: () => null }));
vi.mock('../components/DeputyDialog', () => ({ DeputyDialog: () => null }));

const department = { id: 7, code: 5, departmentName: 'Department seven', abbreviation: 'DS7', admins: [], config: null };

function renderAt(path: string, canChange = false) {
  const view = renderShell(path, canChange);
  // jsdom is "narrow": the sidebar is a drawer, closed until the menu button opens it.
  fireEvent.click(screen.getByRole('button', { name: 'Open menu' }));
  return view;
}

function renderShell(path: string, canChange: boolean) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={client}>
      <ThemeProvider theme={buildTheme('light')}>
        <MemoryRouter initialEntries={[path]}>
          <DepartmentContext.Provider value={{ department, setDepartment: () => {}, canChange, allDepartments: [department] }}>
            <Routes>
              <Route element={<AppLayout />}>
                <Route path="*" element={<div>page</div>} />
              </Route>
            </Routes>
          </DepartmentContext.Provider>
        </MemoryRouter>
      </ThemeProvider>
    </QueryClientProvider>,
  );
}

describe('AppLayout', () => {
  beforeEach(() => {
    mocks.user.supportUrl = null;
    mocks.manualExists = false;
    mocks.pinned.mockResolvedValue([]);
  });

  it('opens the account menu from a real button, so the keyboard can reach it', () => {
    renderShell('/', false);

    const trigger = screen.getByRole('button', { name: 'Account: Sam Carter' });
    expect(trigger).toHaveAttribute('aria-haspopup', 'menu');
    fireEvent.click(trigger);
    expect(screen.getByRole('menuitem', { name: 'Sign out' })).toBeInTheDocument();
    // My work lives in the left menu only.
    expect(screen.queryByRole('menuitem', { name: 'My work' })).not.toBeInTheDocument();
  });

  it('marks the current section on its sub-pages', () => {
    renderAt('/assignments/12');

    expect(screen.getByRole('link', { name: 'Tasks' })).toHaveAttribute('aria-current', 'page');
    expect(screen.getByRole('link', { name: 'Dashboard' })).not.toHaveAttribute('aria-current');
  });

  it('marks an open pinned assignment instead of its section, never both', async () => {
    mocks.pinned.mockResolvedValue([{ id: 12, name: 'Pinned task' }]);
    renderAt('/assignments/12');

    const pinnedLink = await screen.findByRole('link', { name: 'Pinned task' });
    expect(pinnedLink).toHaveAttribute('aria-current', 'page');
    expect(screen.getByRole('link', { name: 'Tasks' })).not.toHaveAttribute('aria-current');
  });

  it('keeps year and department reachable in the drawer when the toolbar hides them', () => {
    renderAt('/', true);

    expect(screen.getByRole('button', { name: /^Year/ })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: /^Department/ })).toBeEnabled();
  });

  it('shows a department that cannot be switched as text, not as a dead button', () => {
    renderAt('/', false);

    expect(screen.queryByRole('button', { name: '5 DS7' })).not.toBeInTheDocument();
    expect(screen.getAllByText('5 DS7').length).toBeGreaterThan(0);
  });

  it('opens the support form in a new tab when Support__Url is set', () => {
    mocks.user.supportUrl = 'https://support.example/form';
    renderAt('/', false);

    const link = screen.getByRole('link', { name: 'Support' });
    expect(link).toHaveAttribute('href', 'https://support.example/form');
    expect(link).toHaveAttribute('target', '_blank');
    expect(link).not.toHaveAttribute('aria-current');
  });

  it('hides the support link while no URL is configured', () => {
    renderAt('/', false);

    expect(screen.queryByRole('link', { name: 'Support' })).not.toBeInTheDocument();
  });

  it('ends the menu with Manual, after Support, while a manual is uploaded', () => {
    mocks.user.supportUrl = 'https://support.example/form';
    mocks.manualExists = true;
    renderAt('/manual', false);

    const manual = screen.getByRole('link', { name: 'Manual' });
    expect(manual).toHaveAttribute('href', '/manual');
    expect(manual).toHaveAttribute('aria-current', 'page');
    const links = screen.getAllByRole('link').map((l) => l.textContent);
    expect(links.indexOf('Manual')).toBe(links.indexOf('Support') + 1);
  });

  it('hides Manual while no manual is uploaded', () => {
    renderAt('/', false);

    expect(screen.queryByRole('link', { name: 'Manual' })).not.toBeInTheDocument();
  });

  it('offers a skip link to the main content', () => {
    renderShell('/', false);

    const skip = screen.getByRole('link', { name: 'Skip to content' });
    fireEvent.click(skip);
    expect(document.getElementById('main')).toHaveFocus();
  });
});
