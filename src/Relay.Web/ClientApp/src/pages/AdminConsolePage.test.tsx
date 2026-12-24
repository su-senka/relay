import { afterEach, describe, expect, it, vi } from 'vitest';
import { render, screen, within } from '@testing-library/react';
import { MemoryRouter } from 'react-router';
import { ThemeProvider } from '@mui/material';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { DepartmentContext } from '../context/department';
import { buildTheme } from '../theme';
import { AdminConsolePage } from './AdminConsolePage';

const user = vi.hoisted(() => ({ current: { id: 'me', name: 'Me', isSuperAdmin: true } }));
vi.mock('../auth/useUser', () => ({ useUser: () => ({ data: user.current }) }));
vi.mock('../hooks/useIsDepartmentAdmin', () => ({ useIsDepartmentAdmin: () => ({ data: true, isPending: false, error: null }) }));
vi.mock('./admin/DepartmentsAdminPanel', () => ({ DepartmentsAdminPanel: () => <div>departments panel</div> }));
vi.mock('./admin/CategoriesPanel', () => ({ CategoriesPanel: () => <div>categories panel</div> }));
vi.mock('./admin/SectionsPanel', () => ({ SectionsPanel: () => <div>sections panel</div> }));
vi.mock('./admin/PositionsPanel', () => ({ PositionsPanel: () => null }));
vi.mock('./admin/ReservationsPanel', () => ({ ReservationsPanel: () => null }));
vi.mock('./admin/TransferPanel', () => ({ TransferPanel: () => null }));
vi.mock('./admin/DepartmentAdminsPanel', () => ({ DepartmentAdminsPanel: () => null }));

const department = { id: 1, code: 1000, departmentName: 'Finance', abbreviation: 'FIN', admins: [], config: null };

function renderAt(url: string, wide: boolean) {
  vi.stubGlobal('matchMedia', (query: string) => ({
    matches: wide && query.includes('min-width'),
    media: query,
    addEventListener: () => {},
    removeEventListener: () => {},
    addListener: () => {},
    removeListener: () => {},
  }));
  render(
    <QueryClientProvider client={new QueryClient()}>
      <ThemeProvider theme={buildTheme('light')}>
        <MemoryRouter initialEntries={[url]}>
          <DepartmentContext.Provider value={{ department, setDepartment: () => {}, canChange: false, allDepartments: [department] }}>
            <AdminConsolePage />
          </DepartmentContext.Provider>
        </MemoryRouter>
      </ThemeProvider>
    </QueryClientProvider>,
  );
}

describe('AdminConsolePage', () => {
  afterEach(() => {
    vi.unstubAllGlobals();
    user.current = { id: 'me', name: 'Me', isSuperAdmin: true };
  });

  it('wide: opens the first panel, and the panel is a link in the URL', () => {
    renderAt('/admin', true);
    expect(screen.getByText('categories panel')).toBeInTheDocument();
    const nav = screen.getByRole('navigation', { name: 'Admin areas' });
    expect(within(nav).getByRole('link', { name: 'Categories' })).toHaveAttribute('aria-current', 'page');
    expect(within(nav).getByRole('link', { name: 'Sections' })).toHaveAttribute('href', '/admin?s=sections');
  });

  it('wide: a link with ?s= lands on that panel', () => {
    renderAt('/admin?s=sections', true);
    expect(screen.getByText('sections panel')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Sections' })).toHaveAttribute('aria-current', 'page');
  });

  it('narrow: a grouped list first, a panel with a way back after', () => {
    renderAt('/admin', false);
    expect(screen.queryByText('categories panel')).not.toBeInTheDocument();
    expect(screen.getByRole('heading', { name: 'Department FIN' })).toBeInTheDocument();
    expect(screen.getByRole('heading', { name: 'App' })).toBeInTheDocument();
    expect(screen.getByRole('link', { name: /Background jobs.*new tab/ })).toHaveAttribute('target', '_blank');
  });

  it('narrow: a panel shows with a link back to the list', () => {
    renderAt('/admin?s=departments', false);
    expect(screen.getByText('departments panel')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Admin' })).toBeInTheDocument();
  });

  it('a department admin sees no app group, and an app-only key falls back', () => {
    user.current = { id: 'me', name: 'Me', isSuperAdmin: false };
    renderAt('/admin?s=departments', true);
    expect(screen.queryByRole('heading', { name: 'App' })).not.toBeInTheDocument();
    expect(screen.getByText('categories panel')).toBeInTheDocument();
  });
});
