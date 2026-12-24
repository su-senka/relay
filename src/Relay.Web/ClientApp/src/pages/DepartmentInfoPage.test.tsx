import { beforeEach, describe, expect, it, vi } from 'vitest';
import { render, screen, within } from '@testing-library/react';
import { MemoryRouter } from 'react-router';
import { ThemeProvider } from '@mui/material';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { DepartmentContext } from '../context/department';
import { buildTheme } from '../theme';
import { DepartmentInfoPage } from './DepartmentInfoPage';

const mocks = vi.hoisted(() => ({ getDepartment: vi.fn(), functions: vi.fn() }));

vi.mock('../api/clients/admin', () => ({ departmentAdminsApi: { getDepartment: mocks.getDepartment } }));
vi.mock('../api/clients/lookups', () => ({ positionsApi: { forDepartment: mocks.functions } }));
vi.mock('../hooks/useProfilePhoto', () => ({ useProfilePhotoBlob: () => ({ data: undefined }) }));

const department = { id: 1, code: 5, departmentName: 'Finance', abbreviation: 'FIN', admins: [], config: null };
const person = (guid: string, displayName: string, email = '') => ({ guid, displayName, email, username: '' });

function renderPage() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={client}>
      <ThemeProvider theme={buildTheme('light')}>
        <MemoryRouter>
          <DepartmentContext.Provider value={{ department, setDepartment: () => {}, canChange: false, allDepartments: [department] }}>
            <DepartmentInfoPage />
          </DepartmentContext.Provider>
        </MemoryRouter>
      </ThemeProvider>
    </QueryClientProvider>,
  );
}

describe('DepartmentInfoPage', () => {
  beforeEach(() => {
    mocks.getDepartment.mockReset().mockResolvedValue({
      department: { ...department, admins: [person('b', 'Lee Green', 'lee@example.com'), person('a', 'Avery Cole', 'avery@example.com')] },
    });
    mocks.functions.mockReset().mockResolvedValue([
      { id: 2, abbreviation: 'DCFO', positionName: 'Deputy CFO', manager: person('c', 'Sam Carter') },
      { id: 1, abbreviation: 'CFO', positionName: 'Chief Financial Officer', manager: null },
    ]);
  });

  it('lists the Department’s Admins and Positions side by side, each in order', async () => {
    renderPage();
    expect(screen.getByRole('heading', { level: 1, name: 'Finance' })).toBeInTheDocument();
    expect(mocks.getDepartment).toHaveBeenCalledWith(1);
    expect(mocks.functions).toHaveBeenCalledWith(1);

    const admins = await screen.findByRole('list', { name: 'Admins' });
    expect(within(admins).getAllByRole('listitem').map((li) => li.textContent)).toEqual([
      'ACAvery Coleavery@example.com',
      'LGLee Greenlee@example.com',
    ]);
    expect(screen.getByText('2 admins')).toBeInTheDocument();

    const functions = await screen.findByRole('list', { name: 'Positions' });
    const rows = within(functions).getAllByRole('listitem');
    // By position: CFO before DCFO. A position nobody holds says so.
    expect(within(rows[0]).getByText('Vacant')).toBeInTheDocument();
    expect(within(rows[0]).getByText('CFO – Chief Financial Officer')).toBeInTheDocument();
    expect(within(rows[1]).getByText('Sam Carter')).toBeInTheDocument();
    expect(screen.getByText('2 positions')).toBeInTheDocument();
  });

  it('is read only: nothing to click', async () => {
    renderPage();
    await screen.findByRole('list', { name: 'Positions' });
    expect(screen.queryAllByRole('button')).toHaveLength(0);
    expect(screen.queryAllByRole('link')).toHaveLength(0);
  });

  it('says so when a list is empty', async () => {
    mocks.getDepartment.mockResolvedValue({ department: { ...department, admins: [] } });
    mocks.functions.mockResolvedValue([]);
    renderPage();
    expect(await screen.findByText('The department has no admin.')).toBeInTheDocument();
    expect(await screen.findByText('The department has no position.')).toBeInTheDocument();
  });
});
