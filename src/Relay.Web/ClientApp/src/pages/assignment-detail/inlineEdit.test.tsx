import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { createMemoryRouter, RouterProvider } from 'react-router';
import { ThemeProvider } from '@mui/material';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { AssignmentState, Relationship } from '../../api/contracts';
import { ApiError } from '../../api/http';
import { ToastProvider } from '../../components/ToastProvider';
import { DepartmentContext } from '../../context/department';
import { buildTheme } from '../../theme';
import { AssignmentDetailPage } from '../AssignmentDetailPage';

const mocks = vi.hoisted(() => ({
  detail: vi.fn(),
  canEdit: vi.fn(),
  patch: vi.fn(),
  addPerson: vi.fn(),
  removePerson: vi.fn(),
  setSolver: vi.fn(),
  childrenOwnedBy: vi.fn(),
  reassignChildrenOwner: vi.fn(),
  isDepartmentAdmin: vi.fn(),
  teams: vi.fn(),
  addTeam: vi.fn(),
}));

vi.mock('../../api/clients/assignments', () => ({
  assignmentsApi: {
    detail: mocks.detail,
    canEdit: mocks.canEdit,
    subordinates: vi.fn().mockResolvedValue([]),
    links: vi.fn().mockResolvedValue([]),
    pinned: vi.fn().mockResolvedValue([]),
    recordView: vi.fn().mockResolvedValue(undefined),
    patch: mocks.patch,
    addPerson: mocks.addPerson,
    removePerson: mocks.removePerson,
    setSolver: mocks.setSolver,
    childrenOwnedBy: mocks.childrenOwnedBy,
    reassignChildrenOwner: mocks.reassignChildrenOwner,
    addTeam: mocks.addTeam,
  },
}));
vi.mock('../../api/clients/teams', () => ({ teamsApi: { forDepartment: mocks.teams } }));
vi.mock('../../api/clients/departments', () => ({ departmentsApi: { isDepartmentAdmin: mocks.isDepartmentAdmin } }));
// The picker's search is not under test: choosing "Chris Young" is one button.
vi.mock('../../components/SinglePersonPicker', () => ({
  SinglePersonPicker: ({ label, onChange }: { label: string; onChange: (p: unknown) => void }) => (
    <button onClick={() => onChange(person('Chris Young'))}>{`Select: ${label}`}</button>
  ),
}));
vi.mock('../../auth/useUser', () => ({ useUser: () => ({ data: { id: 'me', name: 'Me', isSuperAdmin: false } }) }));
vi.mock('../../components/CommentsSection', () => ({ CommentsSection: () => null }));
vi.mock('../../components/AttachmentsSection', () => ({ AttachmentsSection: () => null }));
vi.mock('../../components/ChangeHistory', () => ({ ChangeHistory: () => null }));
vi.mock('../../components/NotificationSettingsButton', () => ({ NotificationSettingsButton: () => null }));
vi.mock('../../components/RichTextEditor', () => ({
  RichTextEditor: ({ label, value, onChange }: { label: string; value: string; onChange: (v: string) => void }) => (
    <textarea aria-label={label} value={value} onChange={(e) => onChange(e.target.value)} />
  ),
}));

const department = { id: 1, code: 5, departmentName: 'Department', abbreviation: 'DEP', admins: [], config: null };
const person = (name: string) => ({ guid: name, displayName: name, username: '', email: '' });

function assignment(over: Record<string, unknown> = {}) {
  return {
    id: 5, parentId: null, level: 0, code: '26014', name: 'Café Q3', year: 2026, state: AssignmentState.Ongoing,
    dateStarted: '2026-01-01T00:00:00', dateOfExpectedCompletion: '2026-12-31T00:00:00',
    percentFinished: 40, category: null, description: '<p>Work description</p>', sections: [{ id: 4, name: 'Payroll', departmentId: 1 }],
    owner: null, solverList: [person('Jordan Lee')], createdBy: person('Ada Author'), coworkers: [], informed: [], dateClosed: null,
    dateCreated: '2026-01-15T09:00:00', position: null, primaryDepartmentId: 1,
    departments: [{ id: 1, code: 5, name: 'Department', abbreviation: 'DEP' }], tags: [], isLocked: false, lockedAtUtc: null,
    lockedBy: null, rowVersion: 'AA==', canReadAttachments: true, depth: 1, hasChildren: false, isReviewSubmitter: false,
    canSubmitForReview: false, canApproveReview: false, openDescendantCount: 0, ...over,
  };
}

const saved = (over: Record<string, unknown> = {}) => ({ rowVersion: 'BB==', detail: assignment(over) });

/** A data router, as in the app: the Description editor guards unsaved text with a blocker. */
function renderAt(id = 5) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  const router = createMemoryRouter([{ path: '/assignments/:id', element: <AssignmentDetailPage /> }], {
    initialEntries: [`/assignments/${id}`],
  });
  return render(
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
}

/** Opens a fact's editor and puts a date in it. */
async function editDate(label: string, input: string, value: string) {
  fireEvent.click(await screen.findByRole('button', { name: `Edit: ${label}` }));
  fireEvent.change(screen.getByLabelText(input), { target: { value } });
  fireEvent.click(screen.getByRole('button', { name: 'Save' }));
}

describe('inline editing on the detail page', () => {
  beforeEach(() => {
    mocks.canEdit.mockReset().mockResolvedValue(true);
    mocks.detail.mockReset().mockResolvedValue(assignment());
    mocks.patch.mockReset().mockResolvedValue(saved());
    mocks.addPerson.mockReset().mockResolvedValue(saved());
    mocks.removePerson.mockReset().mockResolvedValue(saved());
    mocks.setSolver.mockReset().mockResolvedValue(saved());
    mocks.childrenOwnedBy.mockReset().mockResolvedValue({ count: 0, changeable: 0 });
    mocks.reassignChildrenOwner.mockReset().mockResolvedValue({ changed: 0, skipped: 0 });
    mocks.isDepartmentAdmin.mockReset().mockResolvedValue(false);
    mocks.teams.mockReset().mockResolvedValue([]);
  });

  it('offers no editor to a reader', async () => {
    mocks.canEdit.mockResolvedValue(false);
    renderAt();
    expect(await screen.findByRole('heading', { level: 1, name: 'Café Q3' })).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Rename' })).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /^Edit: / })).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Edit' })).not.toBeInTheDocument();
  });

  it('saves a new Deadline with the note asked for, and shows what the server answered', async () => {
    mocks.patch.mockResolvedValue(saved({ dateOfExpectedCompletion: '2026-12-15T00:00:00' }));
    renderAt();
    await editDate('Deadline', 'Deadline', '2026-12-15');

    const dialog = await screen.findByRole('dialog', { name: 'Change note' });
    fireEvent.change(within(dialog).getByRole('textbox'), { target: { value: 'Posunuto poradou.' } });
    fireEvent.click(within(dialog).getByRole('button', { name: 'Save' }));

    await waitFor(() =>
      expect(mocks.patch).toHaveBeenCalledWith(5, {
        dateOfExpectedCompletion: { from: '2026-12-31', to: '2026-12-15' },
        note: 'Posunuto poradou.',
      }),
    );
    expect(await screen.findByRole('button', { name: 'Edit: Deadline' })).toHaveTextContent('15 Dec 2026');
  });

  it('saves without a note on "Save without note", and not at all when the note is closed', async () => {
    renderAt();
    await editDate('Deadline', 'Deadline', '2026-12-15');
    fireEvent.click(within(await screen.findByRole('dialog', { name: 'Change note' })).getByRole('button', { name: 'Cancel' }));
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(mocks.patch).not.toHaveBeenCalled();
    // Still in the editor, with the date typed.
    expect(screen.getByLabelText('Deadline')).toHaveValue('2026-12-15');

    fireEvent.click(screen.getByRole('button', { name: 'Save' }));
    fireEvent.click(await screen.findByRole('button', { name: 'Save without note' }));
    await waitFor(() => expect(mocks.patch.mock.calls[0][1]).toMatchObject({ note: null }));
  });

  it('says a Deadline before the start is wrong in the form\'s words, and sends nothing', async () => {
    renderAt();
    await editDate('Deadline', 'Deadline', '2025-12-01');
    expect(await screen.findByText("The deadline can't be before the start.")).toBeInTheDocument();
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    expect(mocks.patch).not.toHaveBeenCalled();
  });

  it('shows the value someone saved meanwhile; "Overwrite with mine" saves again from it', async () => {
    mocks.patch.mockRejectedValueOnce(
      new ApiError(409, 'Field changed meanwhile', {
        errorCode: 'ASSIGNMENT_FIELD_CONFLICT',
        current: { dateOfExpectedCompletion: '2026-11-30T00:00:00' },
      }),
    );
    renderAt();
    await editDate('Deadline', 'Deadline', '2026-12-15');
    mocks.detail.mockResolvedValue(assignment({ dateOfExpectedCompletion: '2026-11-30T00:00:00' }));
    fireEvent.click(await screen.findByRole('button', { name: 'Save without note' }));

    const dialog = await screen.findByRole('dialog', { name: 'Deadline: changed in the meantime' });
    expect(within(dialog).getByText('30 Nov 2026')).toBeInTheDocument();
    expect(within(dialog).getByText('15 Dec 2026')).toBeInTheDocument();
    fireEvent.click(within(dialog).getByRole('button', { name: 'Overwrite with mine' }));

    await waitFor(() => expect(mocks.patch).toHaveBeenCalledTimes(2));
    expect(mocks.patch.mock.calls[1][1]).toEqual({
      dateOfExpectedCompletion: { from: '2026-11-30T00:00:00', to: '2026-12-15' },
      note: null,
    });
  });

  it('keeps the other value on "Use theirs"', async () => {
    mocks.patch.mockRejectedValueOnce(
      new ApiError(409, 'Field changed meanwhile', { errorCode: 'ASSIGNMENT_FIELD_CONFLICT', current: { name: 'Café 2027' } }),
    );
    renderAt();
    fireEvent.click(await screen.findByRole('button', { name: 'Rename' }));
    fireEvent.change(screen.getByRole('textbox', { name: 'Name' }), { target: { value: 'Café Q4' } });
    mocks.detail.mockResolvedValue(assignment({ name: 'Café 2027' }));
    fireEvent.click(screen.getByRole('button', { name: 'Save' }));

    fireEvent.click(within(await screen.findByRole('dialog', { name: 'Name: changed in the meantime' })).getByRole('button', { name: 'Use theirs' }));

    expect(await screen.findByRole('heading', { level: 1, name: /Café 2027/ })).toBeInTheDocument();
    expect(mocks.patch).toHaveBeenCalledTimes(1);
    expect(screen.getByText('Kept the value someone else saved in the meantime.')).toBeInTheDocument();
  });

  it('will not save an empty name', async () => {
    renderAt();
    fireEvent.click(await screen.findByRole('button', { name: 'Rename' }));
    fireEvent.change(screen.getByRole('textbox', { name: 'Name' }), { target: { value: '  ' } });
    fireEvent.click(screen.getByRole('button', { name: 'Save' }));
    expect(await screen.findByText('Fill in the task name.')).toBeInTheDocument();
    expect(mocks.patch).not.toHaveBeenCalled();
  });

  it('shows the server\'s refusal under the field and stays in the editor', async () => {
    mocks.patch.mockRejectedValue(new ApiError(400, "The deadline can't be before sub-task 26 014 001's deadline (20 Dec 2026)."));
    renderAt();
    await editDate('Deadline', 'Deadline', '2026-12-15');
    fireEvent.click(await screen.findByRole('button', { name: 'Save without note' }));
    expect(await screen.findByText("The deadline can't be before sub-task 26 014 001's deadline (20 Dec 2026).")).toBeInTheDocument();
    expect(screen.getByLabelText('Deadline')).toBeInTheDocument();
  });

  it('asks before a cancel carries open sub-tasks along, and saves only when confirmed', async () => {
    mocks.detail.mockResolvedValue(assignment({ hasChildren: true, openDescendantCount: 3 }));
    renderAt();
    fireEvent.click(await screen.findByRole('button', { name: 'Edit: State' }));
    fireEvent.mouseDown(screen.getByRole('combobox', { name: 'State' }));
    fireEvent.click(await screen.findByRole('option', { name: 'Canceled' }));
    fireEvent.click(screen.getByRole('button', { name: 'Save' }));

    const dialog = await screen.findByRole('dialog', { name: 'Cancel task' });
    expect(within(dialog).getByText(/3 open sub-tasks are canceled too\./)).toBeInTheDocument();
    fireEvent.click(within(dialog).getByRole('button', { name: 'Keep' }));
    await waitFor(() => expect(screen.queryByRole('dialog', { name: 'Cancel task' })).not.toBeInTheDocument());
    expect(mocks.patch).not.toHaveBeenCalled();

    fireEvent.click(await screen.findByRole('button', { name: 'Save' }));
    fireEvent.click(within(await screen.findByRole('dialog', { name: 'Cancel task' })).getByRole('button', { name: 'Cancel task' }));
    fireEvent.click(await screen.findByRole('button', { name: 'Save without note' }));
    await waitFor(() =>
      expect(mocks.patch).toHaveBeenCalledWith(5, { state: { from: AssignmentState.Ongoing, to: AssignmentState.Canceled }, note: null }),
    );
  });

  it('keeps a task canceled with its ancestor, and a parent\'s %, from being changed here', async () => {
    mocks.detail.mockResolvedValue(
      assignment({ state: AssignmentState.Canceled, hasChildren: true, canceledByAncestor: { id: 3, code: '26001', name: 'Root' } }),
    );
    renderAt();
    expect(await screen.findByText(/the parent task is canceled/)).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Edit: State' })).not.toBeInTheDocument();
    expect(screen.getByText(/computed from sub-tasks/)).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Edit: Progress' })).not.toBeInTheDocument();
  });

  it('at 100 % tells a non-solver who sends it for review', async () => {
    renderAt();
    fireEvent.click(await screen.findByRole('button', { name: 'Edit: Progress' }));
    fireEvent.keyDown(screen.getByRole('slider'), { key: 'End' });
    expect(await screen.findByText('Only the solver submits the task for review.')).toBeInTheDocument();
  });

  it('adds a whole team to Coworker in one step and names who already held another role', async () => {
    const team = (id: number, name: string, memberCount: number) =>
      ({ id, departmentId: 1, departmentCode: 5, departmentAbbreviation: 'DEP', name, description: null, memberCount });
    mocks.teams.mockResolvedValue([team(7, 'Facilities', 4), team(8, 'Empty', 0)]);
    mocks.addTeam.mockResolvedValue({ ...saved({ coworkers: [person('A'), person('B'), person('C')] }), added: 3, skipped: ['Jordan Lee'] });
    renderAt();

    fireEvent.click(await screen.findByRole('button', { name: 'Add coworker' }));
    // A team without members adds nobody, so it is not offered.
    expect(screen.queryByRole('button', { name: /^Team Empty/ })).not.toBeInTheDocument();
    fireEvent.click(await screen.findByRole('button', { name: 'Team Facilities, 4 members' }));

    await waitFor(() => expect(mocks.addTeam).toHaveBeenCalledWith(5, 7, Relationship.Coworker));
    expect(await screen.findByText(/^Coworker: 3 people added from team Facilities\./)).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Remove: C (Coworker)' })).toBeInTheDocument();
  });

  it('removes a person at once and offers "Undo" instead of asking first', async () => {
    mocks.detail.mockResolvedValue(assignment({ coworkers: [person('Chris Young')] }));
    renderAt();
    fireEvent.click(await screen.findByRole('button', { name: 'Remove: Chris Young (Coworker)' }));

    await waitFor(() => expect(mocks.removePerson).toHaveBeenCalledWith(5, 'Chris Young', Relationship.Coworker));
    expect(await screen.findByText('Removed: Chris Young (Coworker).')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Undo' }));
    await waitFor(() => expect(mocks.addPerson).toHaveBeenCalledWith(5, person('Chris Young'), Relationship.Coworker));
  });

  it('runs changes of one task one after another', async () => {
    mocks.detail.mockResolvedValue(assignment({ coworkers: [person('Chris Young'), person('Ida Lane')] }));
    let finish = () => {};
    mocks.removePerson.mockImplementationOnce(() => new Promise((resolve) => (finish = () => resolve(saved()))));
    renderAt();
    fireEvent.click(await screen.findByRole('button', { name: 'Remove: Chris Young (Coworker)' }));
    fireEvent.click(screen.getByRole('button', { name: 'Remove: Ida Lane (Coworker)' }));

    await waitFor(() => expect(mocks.removePerson).toHaveBeenCalledTimes(1));
    finish();
    await waitFor(() => expect(mocks.removePerson).toHaveBeenCalledTimes(2));
    expect(mocks.removePerson.mock.calls[1]).toEqual([5, 'Ida Lane', Relationship.Coworker]);
  });

  it('lets the extra Solvers of an older task go, but never the last one', async () => {
    mocks.detail.mockResolvedValue(assignment({ solverList: [person('Jordan Lee'), person('Chris Young')] }));
    const { unmount } = renderAt();
    expect(await screen.findByRole('button', { name: 'Remove: Chris Young (Solver)' })).toBeInTheDocument();
    unmount();

    mocks.detail.mockResolvedValue(assignment());
    renderAt();
    expect(await screen.findByRole('button', { name: 'Change solver' })).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /^Remove: Jordan Lee/ })).not.toBeInTheDocument();
  });

  it('lets only the Responsible, the creator or an admin change the Responsible of a sub-task', async () => {
    mocks.detail.mockImplementation(async (id: number) =>
      id === 3 ? assignment({ id: 3, code: '26003' }) : assignment({ parentId: 3, level: 1, owner: person('Jordan Lee') }),
    );
    const { unmount } = renderAt();
    await waitFor(() => expect(mocks.isDepartmentAdmin).toHaveBeenCalledWith(1, 'me'));
    expect(screen.queryByRole('button', { name: 'Change responsible' })).not.toBeInTheDocument();
    unmount();

    mocks.detail.mockImplementation(async (id: number) =>
      id === 3 ? assignment({ id: 3, code: '26003' }) : assignment({ parentId: 3, level: 1, owner: person('me') }),
    );
    renderAt();
    expect(await screen.findByRole('button', { name: 'Change responsible' })).toBeInTheDocument();
  });
  describe('after a Solver change', () => {
    const changeSolver = async () => {
      mocks.setSolver.mockResolvedValue(saved({ solverList: [person('Chris Young')] }));
      renderAt();
      fireEvent.click(await screen.findByRole('button', { name: 'Change solver' }));
      fireEvent.click(await screen.findByRole('button', { name: 'Select: Solver' }));
    };

    it('offers the new Solver as "Responsible" on the direct sub-tasks of the old one, and posts on "Replace"', async () => {
      mocks.childrenOwnedBy.mockResolvedValue({ count: 2, changeable: 2 });
      mocks.reassignChildrenOwner.mockResolvedValue({ changed: 2, skipped: 0 });
      await changeSolver();

      const dialog = await screen.findByRole('dialog', { name: 'Change the sub-tasks too?' });
      expect(mocks.setSolver).toHaveBeenCalledWith(5, person('Chris Young'));
      expect(mocks.childrenOwnedBy).toHaveBeenCalledWith(5, 'Jordan Lee');
      expect(dialog).toHaveTextContent(
        'Jordan Lee is Responsible on 2 direct sub-tasks. Replace with the new solver Chris Young?',
      );
      expect(dialog).not.toHaveTextContent("can't change");

      fireEvent.click(within(dialog).getByRole('button', { name: 'Replace' }));
      await waitFor(() => expect(mocks.reassignChildrenOwner).toHaveBeenCalledWith(5, 'Jordan Lee', 'Chris Young'));
      expect(await screen.findByText('"Responsible" changed on 2 sub-tasks.')).toBeInTheDocument();
    });

    it('says how many the caller may not change, and "Keep" posts nothing', async () => {
      mocks.childrenOwnedBy.mockResolvedValue({ count: 3, changeable: 2 });
      await changeSolver();

      const dialog = await screen.findByRole('dialog', { name: 'Change the sub-tasks too?' });
      expect(dialog).toHaveTextContent('on 3 direct sub-tasks.');
      expect(dialog).toHaveTextContent("You can't change 1 of them.");
      fireEvent.click(within(dialog).getByRole('button', { name: 'Keep' }));
      await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
      expect(mocks.reassignChildrenOwner).not.toHaveBeenCalled();
    });

    it('asks nothing when no sub-task has the old Solver', async () => {
      await changeSolver();
      await waitFor(() => expect(mocks.childrenOwnedBy).toHaveBeenCalledTimes(1));
      expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    });

    it('asks nothing when the caller can change none of them', async () => {
      mocks.childrenOwnedBy.mockResolvedValue({ count: 2, changeable: 0 });
      await changeSolver();
      await waitFor(() => expect(mocks.childrenOwnedBy).toHaveBeenCalledTimes(1));
      expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    });

    it('does nothing more when the Solver change itself fails', async () => {
      mocks.setSolver.mockRejectedValue(new ApiError(400, 'Nelze.'));
      renderAt();
      fireEvent.click(await screen.findByRole('button', { name: 'Change solver' }));
      fireEvent.click(await screen.findByRole('button', { name: 'Select: Solver' }));

      expect(await screen.findByText('Nelze.')).toBeInTheDocument();
      expect(mocks.childrenOwnedBy).not.toHaveBeenCalled();
    });
  });

  it('edits the Description in place with Save / Cancel and the note', async () => {
    mocks.patch.mockResolvedValue(saved({ description: '<p>New description</p>' }));
    renderAt();
    const description = (await screen.findByRole('heading', { name: 'Description' })).closest<HTMLElement>('.MuiPaper-root')!;
    fireEvent.click(within(description).getByRole('button', { name: 'Edit' }));
    fireEvent.change(within(description).getByRole('textbox', { name: 'Description' }), { target: { value: '<p>New description</p>' } });
    fireEvent.click(within(description).getByRole('button', { name: 'Save' }));
    fireEvent.click(await screen.findByRole('button', { name: 'Save without note' }));

    await waitFor(() =>
      expect(mocks.patch).toHaveBeenCalledWith(5, { description: { from: '<p>Work description</p>', to: '<p>New description</p>' }, note: null }),
    );
    expect(await within(description).findByText('New description')).toBeInTheDocument();
  });
});
