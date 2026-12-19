import { render, screen } from '@testing-library/react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { DepartmentProvider } from './DepartmentProvider';
import { useChosenDepartment, useDepartmentContext } from './department';
import { ApiError } from '../api/http';
import { departmentsApi } from '../api/clients/departments';

const own = { id: 1, code: 1000, departmentName: 'Finance', abbreviation: 'FIN' };
const other = { id: 2, code: 2000, departmentName: 'Operations', abbreviation: 'OPS' };

const state = vi.hoisted(() => ({ superAdmin: true, own: true }));

vi.mock('../auth/useUser', () => ({ useUser: () => ({ data: { id: 'u1', isSuperAdmin: state.superAdmin } }) }));
vi.mock('../hooks/useMyDepartment', () => ({ useMyDepartment: () => ({ data: state.own ? own : undefined, isSuccess: true }) }));
vi.mock('../api/clients/departments', () => ({
  departmentsApi: { isAnyAdmin: vi.fn(async () => ({ isAnyDepartmentAdmin: false })), all: vi.fn() },
}));

function Probe() {
  const { data, isPending } = useChosenDepartment();
  const { allDepartments, noDepartment } = useDepartmentContext();
  return (
    <>
      <span data-testid="department">{data?.abbreviation ?? 'none'}</span>
      <span data-testid="codes">{allDepartments.map((u) => u.code).join(',')}</span>
      <span data-testid="state">{noDepartment ? 'no-department' : isPending ? 'pending' : 'ready'}</span>
    </>
  );
}

function renderProvider() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  render(
    <QueryClientProvider client={client}>
      <DepartmentProvider>
        <Probe />
      </DepartmentProvider>
    </QueryClientProvider>,
  );
}

describe('DepartmentProvider', () => {
  beforeEach(() => {
    window.localStorage.clear();
    state.superAdmin = true;
    state.own = true;
  });

  it('restores the stored department from the list of all departments', async () => {
    vi.mocked(departmentsApi.all).mockResolvedValue([own, other] as never);
    window.localStorage.setItem('relay.chosenDepartment', '2');
    renderProvider();
    expect(await screen.findByText('OPS')).toBeInTheDocument();
  });

  // A failed list used to leave every page loading for good.
  it('falls back to the own department when the list of all departments fails', async () => {
    vi.mocked(departmentsApi.all).mockRejectedValue(new ApiError(500, 'Server Error'));
    window.localStorage.setItem('relay.chosenDepartment', '2');
    renderProvider();
    expect(await screen.findByText('FIN')).toBeInTheDocument();
  });

  // A department admin's list holds only the departments they administer.
  it('adds the own department to the list when it is not administered, without duplicates', async () => {
    vi.mocked(departmentsApi.all).mockResolvedValue([other] as never);
    renderProvider();
    expect(await screen.findByText('1000,2000')).toBeInTheDocument();
  });

  it('does not repeat the own department when the list already has it', async () => {
    vi.mocked(departmentsApi.all).mockResolvedValue([own, other] as never);
    renderProvider();
    expect(await screen.findByText('1000,2000')).toBeInTheDocument();
  });

  it('marks someone in no department who administers none, so pages stop waiting', async () => {
    state.superAdmin = false;
    state.own = false;
    renderProvider();
    expect(await screen.findByText('no-department')).toBeInTheDocument();
  });

  it('starts a super admin who is in no department in the first department', async () => {
    state.own = false;
    vi.mocked(departmentsApi.all).mockResolvedValue([own, other] as never);
    renderProvider();
    expect(await screen.findByText('FIN')).toBeInTheDocument();
    expect(screen.getByTestId('state')).toHaveTextContent('ready');
  });
});
