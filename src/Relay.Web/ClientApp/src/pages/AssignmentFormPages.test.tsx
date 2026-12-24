import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { createMemoryRouter, RouterProvider } from 'react-router';
import { ThemeProvider } from '@mui/material';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { AssignmentState } from '../api/contracts';
import { ApiError } from '../api/http';
import { ToastProvider } from '../components/ToastProvider';
import { DepartmentContext } from '../context/department';
import { buildTheme } from '../theme';
import { AssignmentCreatePage } from './AssignmentCreatePage';

const mocks = vi.hoisted(() => ({
  detail: vi.fn(),
  create: vi.fn(),
  canCreateTopLevel: vi.fn(),
  isDepartmentAdmin: vi.fn(),
  user: { id: 'me', name: 'Me', isSuperAdmin: false },
  upload: vi.fn(),
  searchPeople: vi.fn(),
}));

vi.mock('../api/clients/assignments', () => ({
  assignmentsApi: { detail: mocks.detail, create: mocks.create, canCreateTopLevel: mocks.canCreateTopLevel },
}));
vi.mock('../api/clients/lookups', () => ({
  categoriesApi: { forDepartment: vi.fn().mockResolvedValue([]) },
  sectionsLookupApi: {
    forDepartment: vi.fn(async (departmentId: number) => (departmentId === 2 ? [{ id: 7, name: 'Treasury' }] : [{ id: 4, name: 'Payroll' }])),
  },
  tagsApi: { all: vi.fn().mockResolvedValue([]) },
  positionsApi: { forDepartment: vi.fn().mockResolvedValue([]) },
  peopleApi: { search: mocks.searchPeople },
}));
vi.mock('../api/clients/attachments', () => ({ attachmentsApi: { upload: mocks.upload } }));
vi.mock('../api/clients/admin', () => ({ reservationsApi: { list: vi.fn().mockResolvedValue([]) } }));
vi.mock('../api/clients/departments', () => ({
  departmentsApi: {
    all: vi.fn().mockResolvedValue([{ id: 2, code: 6, departmentName: 'Operations', abbreviation: 'OPS' }]),
    isDepartmentAdmin: mocks.isDepartmentAdmin,
  },
}));
vi.mock('../auth/useUser', () => ({ useUser: () => ({ data: mocks.user }) }));
vi.mock('../components/RichTextEditor', () => ({
  RichTextEditor: ({ label, value, onChange }: { label: string; value: string; onChange: (v: string) => void }) => (
    <textarea aria-label={label} value={value} onChange={(e) => onChange(e.target.value)} />
  ),
}));

const department = { id: 1, code: 5, departmentName: 'Department', abbreviation: 'DEP', admins: [], config: null };
const person = { guid: 'g', displayName: 'Jordan Lee', username: '', email: '' };

function detail(over: Record<string, unknown> = {}) {
  return {
    id: 5, parentId: null, level: 0, code: '26014', name: 'Café Q3', year: 2026, state: AssignmentState.Ongoing,
    dateStarted: '2026-01-01T00:00:00', dateOfExpectedCompletion: '2026-12-31T00:00:00',
    percentFinished: 40, category: null, description: '<p>x</p>', sections: [{ id: 4, name: 'Payroll' }],
    owner: person, position: null, solverList: [person], createdBy: person,
    coworkers: [], informed: [], dateClosed: null, departments: [], tags: [], isLocked: false, lockedAtUtc: null,
    lockedBy: null, rowVersion: 'AA==', canReadAttachments: true, depth: 1, hasChildren: false, isReviewSubmitter: false,
    canSubmitForReview: false, canApproveReview: false, canCreateSubAssignment: true, ...over,
  };
}

function renderRoutes(path: string) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  const router = createMemoryRouter(
    [
      { path: '/assignments', element: <div>seznam</div> },
      { path: '/assignments/new', element: <AssignmentCreatePage /> },
      { path: '/assignments/:id', element: <div>detail</div> },
    ],
    { initialEntries: [path] },
  );
  render(
    <QueryClientProvider client={client}>
      <ThemeProvider theme={buildTheme('light')}>
        <ToastProvider>
          <DepartmentContext.Provider value={{ department, setDepartment: () => {}, canChange: false, allDepartments: [department] }}>
            <RouterProvider router={router} />
          </DepartmentContext.Provider>
        </ToastProvider>
      </ThemeProvider>
    </QueryClientProvider>,
  );
  return router;
}

describe('assignment forms', () => {
  beforeEach(() => {
    mocks.detail.mockReset().mockResolvedValue(detail());
    mocks.create.mockReset().mockResolvedValue({ id: 99 });
    mocks.canCreateTopLevel.mockReset().mockResolvedValue(true);
    mocks.isDepartmentAdmin.mockReset().mockResolvedValue(false);
    mocks.user.isSuperAdmin = false;
    mocks.upload.mockReset().mockResolvedValue({});
    mocks.searchPeople.mockReset().mockResolvedValue([]);
  });

  it('does not scold a fresh form, then marks every missing field and focuses the first', async () => {
    renderRoutes('/assignments/new');
    const save = await screen.findByRole('button', { name: 'Create task' });
    expect(screen.queryByText('Fill in the task name.')).not.toBeInTheDocument();
    // A new task now comes with a deadline; clear it to see the message.
    fireEvent.change(screen.getByLabelText(/Deadline/), { target: { value: '' } });

    fireEvent.click(save);

    expect(await screen.findByText('Fill in the task name.')).toBeInTheDocument();
    expect(screen.getByText('Fill in the deadline.')).toBeInTheDocument();
    expect(screen.getByText('Pick a solver.')).toBeInTheDocument();
    expect(screen.getByText('Pick at least one section.')).toBeInTheDocument();
    await waitFor(() => expect(screen.getByRole('textbox', { name: /Name/ })).toHaveFocus());
    expect(mocks.create).not.toHaveBeenCalled();
  });

  it('refuses a top-level task to a plain user, with no form', async () => {
    mocks.canCreateTopLevel.mockResolvedValue(false);
    renderRoutes('/assignments/new');
    expect(await screen.findByText(/You can't create a top-level task/)).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Create task' })).not.toBeInTheDocument();
  });

  it('refuses a sub-task under a task the caller may not add to, with no form', async () => {
    mocks.detail.mockResolvedValue(detail({ canCreateSubAssignment: false }));
    renderRoutes('/assignments/new?parentId=5');
    expect(await screen.findByText(/You can't create a sub-task/)).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Create task' })).not.toBeInTheDocument();
  });

  it('shows no position as empty, not the Responsible or "undefined — undefined"', async () => {
    renderRoutes('/assignments/new');
    const owner = await screen.findByRole('combobox', { name: 'Responsible' });
    expect(owner).toHaveValue('');
    // Level 1 has the position holder; there is no Responsible person to pick.
    expect(screen.getAllByRole('combobox', { name: 'Responsible' })).toHaveLength(1);
  });

  it('makes the parent\'s Solver the "Responsible" of a new sub-task, changeable', async () => {
    renderRoutes('/assignments/new?parentId=5');
    const owner = await screen.findByRole('combobox', { name: 'Responsible' });
    expect(owner).toHaveValue('Jordan Lee');
    expect(owner).toBeEnabled();
    expect(screen.getAllByRole('combobox', { name: 'Responsible' })).toHaveLength(1);
  });

  it('asks before throwing away changes, and keeps them on "Keep editing"', async () => {
    const router = renderRoutes('/assignments/new');
    const name = await screen.findByRole('textbox', { name: /Name/ });
    fireEvent.change(name, { target: { value: 'Café Q4' } });

    fireEvent.click(screen.getByRole('link', { name: 'Cancel' }));
    expect(await screen.findByRole('dialog', { name: 'Discard changes?' })).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'Keep editing' }));
    await waitFor(() => expect(screen.queryByRole('dialog', { name: 'Discard changes?' })).not.toBeInTheDocument());
    expect(router.state.location.pathname).toBe('/assignments/new');
    expect(screen.getByRole('textbox', { name: /Name/ })).toHaveValue('Café Q4');

    fireEvent.click(screen.getByRole('link', { name: 'Cancel' }));
    fireEvent.click(await screen.findByRole('button', { name: 'Discard' }));
    await waitFor(() => expect(router.state.location.pathname).toBe('/assignments'));
  });

  it('names the level, from the hierarchy', async () => {
    mocks.detail.mockResolvedValue(detail({ parentId: 3, level: 0, depth: 2 }));
    renderRoutes('/assignments/new?parentId=5');
    expect(await screen.findByRole('heading', { name: 'Level 3 task' })).toBeInTheDocument();
  });

  it("numbers a shared task automatically, and drops a removed Department's Sections", async () => {
    mocks.user.isSuperAdmin = true;
    renderRoutes('/assignments/new');
    fireEvent.click(await screen.findByRole('switch', { name: /Share with another department/ }));
    const auto = screen.getByRole('switch', { name: /Assign a number automatically/ });
    expect(auto).toBeChecked();
    expect(auto).toBeEnabled();

    fireEvent.mouseDown(screen.getByRole('combobox', { name: 'Add department' }));
    fireEvent.click(await screen.findByRole('option', { name: '6 OPS' }));
    fireEvent.click(screen.getByRole('button', { name: 'Add' }));

    fireEvent.mouseDown(screen.getByRole('combobox', { name: /Sections/ }));
    fireEvent.click(await screen.findByRole('option', { name: 'Treasury' }));
    expect(screen.getByRole('button', { name: 'OPS: Treasury' })).toBeInTheDocument();

    const brChip = screen.getAllByRole('button', { name: 'OPS' }).find((b) => b.querySelector('.MuiChip-deleteIcon'))!;
    fireEvent.click(brChip.querySelector('.MuiChip-deleteIcon')!);
    await waitFor(() => expect(screen.queryByRole('button', { name: 'OPS: Treasury' })).not.toBeInTheDocument());
  });

  it('says the search is limited, not that nobody exists, when the API answers 429', async () => {
    renderRoutes('/assignments/new');
    mocks.searchPeople.mockRejectedValue(new ApiError(429, 'Too Many Requests'));
    const solver = await screen.findByRole('combobox', { name: /Solver/ });
    solver.focus();
    fireEvent.change(solver, { target: { value: 'Jordan' } });

    expect(await screen.findByText('Too many searches in a short time. Try again in a moment.')).toBeInTheDocument();
    expect(screen.queryByText('Nobody found')).not.toBeInTheDocument();
  });

  describe('attachments picked while creating', () => {
    const file = (name: string, content = 'x') => new File([content], name);
    const pick = (...files: File[]) =>
      fireEvent.change(document.querySelector('input[type="file"]')!, { target: { files } });

    /** A sub-task: the parent gives the dates and sections, so a name and a Solver make it valid. */
    async function fillSubTask() {
      const router = renderRoutes('/assignments/new?parentId=5');
      mocks.searchPeople.mockResolvedValue([person]);
      fireEvent.change(await screen.findByRole('textbox', { name: /Name/ }), { target: { value: 'Inputs' } });
      // Unfocused, the picker puts its text back on the next render.
      const solver = screen.getByRole('combobox', { name: /Solver/ });
      solver.focus();
      fireEvent.change(solver, { target: { value: 'Jordan' } });
      // The search waits out the picker's debounce.
      await waitFor(() => expect(mocks.searchPeople).toHaveBeenCalledWith('Jordan', 10, 5));
      fireEvent.click(await screen.findByRole('option', { name: 'Jordan Lee' }));
      return router;
    }

    it('turns down an empty file and a second one of the same name at once, and lets one be removed', async () => {
      renderRoutes('/assignments/new');
      expect(await screen.findByText('The files upload right after the task is created.')).toBeInTheDocument();

      pick(file('plan.pdf'), file('empty.txt', ''), file('PLAN.pdf'), file('budget.xlsx'));

      const list = screen.getByRole('list', { name: 'Picked attachments' });
      expect(within(list).getAllByRole('listitem').map((li) => li.textContent)).toEqual(['plan.pdf1\u00a0B', 'budget.xlsx1\u00a0B']);
      expect(screen.getByRole('alert')).toHaveTextContent(
        "Not added: empty.txt (The file is empty (0 B) and can't be uploaded.), PLAN.pdf (a file with the same name is already picked).",
      );

      // The removed row folds away first.
      fireEvent.click(screen.getByRole('button', { name: 'Remove plan.pdf' }));
      await waitFor(() => expect(within(list).getAllByRole('listitem')).toHaveLength(1));
    });

    it('uploads them one by one after the task is saved, then opens it', async () => {
      await fillSubTask();
      pick(file('a.pdf'), file('b.docx'));
      let finishFirst = () => {};
      mocks.upload.mockImplementationOnce(() => new Promise<void>((resolve) => (finishFirst = resolve)));

      fireEvent.click(screen.getByRole('button', { name: 'Create task' }));

      expect(await screen.findByRole('button', { name: 'Uploading 0/2…' })).toBeDisabled();
      expect(mocks.create).toHaveBeenCalledTimes(1);
      expect(mocks.upload).toHaveBeenCalledTimes(1);
      expect(mocks.upload.mock.calls[0][1]).toMatchObject({ assignmentId: 99, departmentCode: 5, overwrite: false });
      finishFirst();
      await waitFor(() => expect(screen.getByText('detail')).toBeInTheDocument());
      expect(mocks.upload.mock.calls.map((c) => (c[0] as File).name)).toEqual(['a.pdf', 'b.docx']);
    });

    it('keeps the task when an upload fails and hands the detail the files to add again', async () => {
      const router = await fillSubTask();
      pick(file('a.pdf'), file('b.docx'));
      mocks.upload.mockResolvedValueOnce({}).mockRejectedValueOnce(new ApiError(409, 'Conflict'));

      fireEvent.click(screen.getByRole('button', { name: 'Create task' }));

      await waitFor(() => expect(router.state.location.pathname).toBe('/assignments/99'));
      expect(router.state.location.state).toEqual({ failedUploads: ['b.docx (An attachment with the same name already exists.)'] });
    });

    it('does not let the files be left behind unasked', async () => {
      const router = renderRoutes('/assignments/new');
      await screen.findByText('The files upload right after the task is created.');
      pick(file('a.pdf'));

      fireEvent.click(screen.getByRole('link', { name: 'Cancel' }));

      expect(await screen.findByRole('dialog', { name: 'Discard changes?' })).toBeInTheDocument();
      expect(router.state.location.pathname).toBe('/assignments/new');
    });
  });
});
