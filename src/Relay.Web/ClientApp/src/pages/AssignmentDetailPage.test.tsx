import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router';
import { ThemeProvider } from '@mui/material';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { AssignmentState, TransferNoticeKind } from '../api/contracts';
import { ApiError } from '../api/http';
import { ToastProvider } from '../components/ToastProvider';
import { DepartmentContext } from '../context/department';
import { buildTheme } from '../theme';
import { AssignmentDetailPage } from './AssignmentDetailPage';

const mocks = vi.hoisted(() => ({ detail: vi.fn(), canEdit: vi.fn(), subordinates: vi.fn(), transfer: vi.fn() }));

vi.mock('../api/clients/assignments', () => ({
  assignmentsApi: {
    detail: mocks.detail,
    canEdit: mocks.canEdit,
    subordinates: mocks.subordinates,
    transfer: mocks.transfer,
    pinned: vi.fn().mockResolvedValue([]),
    recordView: vi.fn().mockResolvedValue(undefined),
  },
}));
vi.mock('../auth/useUser', () => ({ useUser: () => ({ data: { id: 'me', name: 'Me' } }) }));
vi.mock('../components/CommentsSection', () => ({ CommentsSection: () => <div>comments</div> }));
vi.mock('../components/AttachmentsSection', () => ({
  AttachmentsSection: ({ failedUploads }: { failedUploads?: string[] }) => (
    <div>attachments{failedUploads?.length ? `, not uploaded: ${failedUploads.join(', ')}` : ''}</div>
  ),
}));
vi.mock('../components/ChangeHistory', () => ({ ChangeHistory: () => <div>history</div> }));
vi.mock('../components/NotificationSettingsButton', () => ({ NotificationSettingsButton: () => null }));

const department = { id: 1, code: 5, departmentName: 'Department', abbreviation: 'DEP', admins: [], config: null };
const person = (name: string) => ({ guid: name, displayName: name, username: '', email: '' });

function assignment(over: Record<string, unknown> = {}) {
  return {
    id: 5, parentId: null, level: 0, code: '26014', name: 'Café Q3', year: 2026, state: AssignmentState.Ongoing,
    dateStarted: '2026-01-01', dateOfExpectedCompletion: '2099-01-01T00:00:00',
    percentFinished: 40, category: null, description: '<p>Work description</p>', sections: [], owner: null,
    solverList: [person('Jordan Lee')], createdBy: person('Ada Author'), coworkers: [], informed: [], dateClosed: null,
    dateCreated: '2026-01-15T09:00:00', position: null, primaryDepartmentId: 1,
    departments: [{ id: 1, code: 5, name: 'Department', abbreviation: 'DEP' }], tags: [], isLocked: false, lockedAtUtc: null,
    lockedBy: null, rowVersion: 'AA==', canReadAttachments: true, depth: 1, hasChildren: false, isReviewSubmitter: false,
    canSubmitForReview: false, canApproveReview: false, ...over,
  };
}

function renderAt(id: number, state?: unknown) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={client}>
      <ThemeProvider theme={buildTheme('light')}>
        <ToastProvider>
          <MemoryRouter initialEntries={[{ pathname: `/assignments/${id}`, state }]}>
            <DepartmentContext.Provider value={{ department, setDepartment: () => {}, canChange: false, allDepartments: [department] }}>
              <Routes>
                <Route path="/assignments/:id" element={<AssignmentDetailPage />} />
              </Routes>
            </DepartmentContext.Provider>
          </MemoryRouter>
        </ToastProvider>
      </ThemeProvider>
    </QueryClientProvider>,
  );
}

describe('AssignmentDetailPage', () => {
  beforeEach(() => {
    mocks.canEdit.mockReset().mockResolvedValue(true);
    mocks.subordinates.mockReset().mockResolvedValue([]);
    mocks.detail.mockReset().mockImplementation(async (id: number) =>
      id === 3 ? assignment({ id: 3, code: '26003', name: 'Parent' }) : assignment(),
    );
  });

  it('leads with the name, then the number and one status line', async () => {
    renderAt(5);

    expect(await screen.findByRole('heading', { level: 1, name: 'Café Q3' })).toBeInTheDocument();
    expect(screen.getByText('26 014')).toBeInTheDocument();
    expect(screen.getByText('40 % done')).toBeInTheDocument();
    // Priorita is not shown anywhere.
    expect(screen.queryByText(/priorit/i)).not.toBeInTheDocument();
    expect(screen.getByText('Work description')).toBeInTheDocument();
  });

  it('copies the formatted number from the header, and a clean link from the menu', async () => {
    const writeText = vi.fn().mockResolvedValue(undefined);
    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true });
    renderAt(5);

    fireEvent.click(await screen.findByRole('button', { name: 'Copy number' }));
    await waitFor(() => expect(writeText).toHaveBeenCalledWith('26 014'));
    expect(await screen.findByText('Number copied.')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'More actions' }));
    const menu = screen.getByRole('menu', { name: 'More actions' });
    fireEvent.click(within(menu).getByRole('menuitem', { name: 'Copy link' }));
    await waitFor(() => expect(writeText).toHaveBeenCalledWith(`${window.location.origin}/assignments/5`));

    fireEvent.click(screen.getByRole('button', { name: 'More actions' }));
    fireEvent.click(within(screen.getByRole('menu', { name: 'More actions' })).getByRole('menuitem', { name: 'Copy number' }));
    await waitFor(() => expect(writeText).toHaveBeenCalledTimes(3));
  });

  it('shows attachments only to someone who may read them', async () => {
    renderAt(5);
    expect(await screen.findByText('attachments')).toBeInTheDocument();
  });

  it('hands Attachments the files the create form could not upload', async () => {
    renderAt(5, { failedUploads: ['b.docx (reason)'] });
    expect(await screen.findByText('attachments, not uploaded: b.docx (reason)')).toBeInTheDocument();
  });

  it('leaves the attachments out for someone who may not read them', async () => {
    mocks.detail.mockImplementation(async (id: number) => assignment({ id, canReadAttachments: false }));
    renderAt(5);

    expect(await screen.findByRole('heading', { level: 1, name: 'Café Q3' })).toBeInTheDocument();
    expect(screen.queryByText('attachments')).not.toBeInTheDocument();
    expect(screen.getByText('comments')).toBeInTheDocument();
  });

  it('says plainly when a linked assignment is gone or not visible', async () => {
    mocks.detail.mockRejectedValue(new ApiError(404, 'Not found'));
    renderAt(99);

    expect(await screen.findByRole('heading', { level: 1, name: 'Task not available' })).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Back to tasks' })).toHaveAttribute('href', '/assignments');
  });

  it('is edited in place, with no edit page, and keeps occasional actions in the ⋯ menu', async () => {
    renderAt(5);
    // each value is its own editor.
    expect(await screen.findByRole('button', { name: 'Rename' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Edit: Deadline' })).toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'Edit' })).not.toBeInTheDocument();

    // Pinning is a toggle in the header, not a menu item.
    expect(screen.getByRole('button', { name: 'Pin' })).toHaveAttribute('aria-pressed', 'false');

    fireEvent.click(screen.getByRole('button', { name: 'More actions' }));
    const menu = screen.getByRole('menu', { name: 'More actions' });
    for (const item of ['Show hierarchy', 'Print report', 'Copy link', 'Lock…', 'Carry over to next year…'])
      expect(within(menu).getByRole('menuitem', { name: item })).toBeInTheDocument();
    expect(within(menu).queryByRole('menuitem', { name: 'Pin' })).not.toBeInTheDocument();
  });

  it('makes the review step the primary action when there is one', async () => {
    mocks.detail.mockResolvedValue(assignment({ percentFinished: 100, canSubmitForReview: true }));
    renderAt(5);

    const submit = await screen.findByRole('button', { name: 'Submit for review' });
    expect(submit).toHaveClass('MuiButton-contained');
  });

  // The buttons follow the server, not a guess.
  it('offers no review step the server would refuse, even on an editable task at 100 %', async () => {
    mocks.detail.mockResolvedValue(assignment({ percentFinished: 100, canSubmitForReview: false }));
    renderAt(5);

    expect(await screen.findByRole('button', { name: 'Rename' })).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Submit for review' })).not.toBeInTheDocument();
  });

  it('offers approval to whoever the server says may approve', async () => {
    mocks.canEdit.mockResolvedValue(false);
    mocks.detail.mockResolvedValue(assignment({ state: AssignmentState.InReview, canApproveReview: true }));
    renderAt(5);

    expect(await screen.findByRole('button', { name: 'Approve' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Send back for rework' })).toBeInTheDocument();
  });

  it('says where a sub-assignment lives, with a link to its parent', async () => {
    mocks.detail.mockImplementation(async (id: number) =>
      id === 3 ? assignment({ id: 3, code: '26003', name: 'Parent' }) : assignment({ parentId: 3, level: 1 }),
    );
    renderAt(5);

    expect(await screen.findByRole('link', { name: '26 003 - Parent' })).toHaveAttribute('href', '/assignments/3');
  });

  // Item 9c, and the lock rule for what it names.
  it('names and links the ancestor that canceled it, unless the reader may not open it', async () => {
    const canceled = { state: AssignmentState.Canceled, parentId: 3, level: 1 };
    mocks.detail.mockResolvedValue(assignment({ ...canceled, canceledByAncestor: { id: 2, code: '26002', name: 'Root' } }));
    const { unmount } = renderAt(5);
    expect(await screen.findByRole('link', { name: '26 002 - Root' })).toHaveAttribute('href', '/assignments/2');
    unmount();

    mocks.detail.mockResolvedValue(assignment({ ...canceled, canceledByAncestor: { id: null, code: null, name: null } }));
    renderAt(5);
    expect(await screen.findByText('Reopens with its parent task.')).toBeInTheDocument();
    expect(screen.queryByRole('link', { name: /Root|–/ })).not.toBeInTheDocument();
  });

  const facts = async (title: string) => (await screen.findByRole('heading', { name: title })).closest<HTMLElement>('.MuiPaper-root')!;

  it('level 1: the Responsible is whoever holds the position; the function stays in Details', async () => {
    mocks.detail.mockResolvedValue(
      assignment({
        owner: person('Ada Author'),
        position: { id: 2, abbreviation: 'CFO', positionName: 'Chief Financial Officer', manager: person('Riley Morgan') },
      }),
    );
    renderAt(5);

    const osoby = within(await facts('People'));
    expect(osoby.getByText('Responsible')).toBeInTheDocument();
    expect(osoby.getByText('Riley Morgan')).toBeInTheDocument();
    expect(osoby.queryByText('Ada Author')).not.toBeInTheDocument();
    expect(osoby.getByText('Solver')).toBeInTheDocument();
    const details = within(await facts('Details'));
    expect(details.getByText('CFO — Chief Financial Officer')).toBeInTheDocument();
    expect(details.getByText(/^Ada Author · /)).toBeInTheDocument();
  });

  it('reads Started before Deadline', async () => {
    renderAt(5);
    const labels = (await facts('Details')).querySelectorAll('dt');
    const order = [...labels].map((dt) => dt.textContent);
    expect(order.indexOf('Started')).toBe(order.indexOf('Deadline') - 1);
  });

  it('level 1 without a position leaves the Responsible row out', async () => {
    mocks.detail.mockResolvedValue(assignment({ owner: person('Ada Author') }));
    renderAt(5);

    expect(within(await facts('People')).queryByText('Responsible')).not.toBeInTheDocument();
  });

  it('below level 1: the Responsible person, Informed, no position, sections by department', async () => {
    mocks.canEdit.mockResolvedValue(false);
    mocks.detail.mockImplementation(async (id: number) =>
      id === 3
        ? assignment({ id: 3, code: '26003', name: 'Parent' })
        : assignment({
            parentId: 3,
            level: 1,
            owner: person('Robin Owens'),
            informed: [person('Ivo Info')],
            position: { id: 2, abbreviation: 'CFO', positionName: 'Chief Financial Officer', manager: person('Riley Morgan') },
            departments: [{ id: 1, code: 5, name: 'Department', abbreviation: 'DEP' }, { id: 4, code: 9, name: 'Other', abbreviation: 'OTH' }],
            sections: [{ id: 8, name: 'Warehouse', departmentId: 4 }, { id: 7, name: 'Accounting', departmentId: 1 }, { id: 6, name: 'Archive', departmentId: 1 }],
          }),
    );
    renderAt(5);

    const osoby = within(await facts('People'));
    expect(osoby.getByText('Robin Owens')).toBeInTheDocument();
    expect(osoby.getByText('Informed')).toBeInTheDocument();
    const details = within(await facts('Details'));
    expect(details.queryByText('Responsible')).not.toBeInTheDocument();
    expect(details.getByText('Department: sections')).toBeInTheDocument();
    expect(details.getByText('DEP:')).toBeInTheDocument();
    expect(details.getByText('OTH:')).toBeInTheDocument();
    expect(details.getAllByText(/^(Archive|Accounting|Warehouse)$/).map((e) => e.textContent)).toEqual(['Accounting', 'Archive', 'Warehouse']);
  });

  it('lists sub-assignments as real links and keeps empty sections to one line', async () => {
    mocks.subordinates.mockResolvedValue([
      {
        id: 8, parentId: 5, level: 1, code: '26014001', name: 'Inputs', description: '', state: AssignmentState.Ongoing,
        managerOwner: null, solverList: [], coworkers: [], dateStarted: '2026-01-01',
        dateOfExpectedCompletion: '2099-01-01T00:00:00', sections: [], percentFinished: 0, category: null, departments: [],
        hasChildren: false, isLocked: false,
      },
    ]);
    renderAt(5);

    expect(await screen.findByRole('link', { name: 'Inputs' })).toHaveAttribute('href', '/assignments/8');
    expect(screen.getByRole('heading', { name: 'Sub-tasks (1)' })).toBeInTheDocument();
  });
});

describe('AssignmentDetailPage: Carry over to next year', () => {
  const openTransfer = async () => {
    fireEvent.click(await screen.findByRole('button', { name: 'More actions' }));
    fireEvent.click(within(screen.getByRole('menu', { name: 'More actions' })).getByRole('menuitem', { name: 'Carry over to next year…' }));
  };

  beforeEach(() => {
    mocks.canEdit.mockReset().mockResolvedValue(true);
    mocks.subordinates.mockReset().mockResolvedValue([]);
    mocks.detail.mockReset().mockResolvedValue(assignment());
    mocks.transfer
      .mockReset()
      .mockImplementation((_request: unknown, force: boolean) =>
        Promise.resolve({
          executed: force,
          notices: [{ originId: 5, originCode: '26014', code: '27045', kind: TransferNoticeKind.Renumbered }],
          transferred: [],
        }),
      );
  });

  it('asks which sub-tasks go along, then shows the check before moving', async () => {
    const row = (id: number, code: string, name: string, isTransfered: boolean) => ({
      id, parentId: 5, level: 1, code, name, description: '', state: AssignmentState.Ongoing, managerOwner: null,
      solverList: [], coworkers: [], dateStarted: '2026-01-01', dateOfExpectedCompletion: '2099-01-01T00:00:00',
      sections: [], percentFinished: 0, category: null, departments: [], hasChildren: false, isLocked: false, isTransfered,
    });
    mocks.subordinates.mockResolvedValue([row(51, '26014001', 'Inputs', false), row(52, '26014002', 'Already carried over', true)]);
    renderAt(5);
    await openTransfer();

    const picker = await screen.findByRole('dialog', { name: 'Move the sub-tasks too?' });
    expect(within(picker).queryByLabelText(/Already carried over/)).not.toBeInTheDocument();
    expect(within(picker).getByLabelText(/Inputs/)).not.toBeChecked();
    fireEvent.click(within(picker).getByLabelText(/Inputs/));
    fireEvent.click(within(picker).getByRole('button', { name: 'Continue' }));

    const confirm = await screen.findByRole('dialog', { name: 'Carry over to 2027?' });
    expect(mocks.transfer).toHaveBeenCalledTimes(1);
    expect(mocks.transfer.mock.calls[0]).toEqual([
      { assTransferData: [{ id: 5, reservations: [], childrenToTransfer: [{ id: 51, reservations: [], childrenToTransfer: [] }] }], authorGuid: 'me' },
      false,
    ]);
    expect(confirm).toHaveTextContent('Along with it: 1 sub-task.');
    expect(confirm).toHaveTextContent('26 014 → 27 045');

    fireEvent.click(within(confirm).getByRole('button', { name: 'Carry over' }));
    await waitFor(() => expect(mocks.transfer).toHaveBeenCalledTimes(2));
    expect(mocks.transfer.mock.calls[1][1]).toBe(true);
    expect(await screen.findByText('Task carried over to the next year.')).toBeInTheDocument();
  });

  it('goes straight to the check when there are no sub-tasks to take along', async () => {
    renderAt(5);
    await openTransfer();

    expect(await screen.findByRole('dialog', { name: 'Carry over to 2027?' })).toBeInTheDocument();
    expect(screen.queryByRole('dialog', { name: 'Move the sub-tasks too?' })).not.toBeInTheDocument();
  });

  it('offers a sub-task once its parent is in the next year, and nothing already moved', async () => {
    const sub = assignment({ id: 6, parentId: 3, code: '26003002', name: 'Left behind' });
    mocks.detail.mockImplementation(async (id: number) =>
      id === 3 ? assignment({ id: 3, code: '26003', name: 'Parent', isTransfered: true }) : sub,
    );
    renderAt(6);
    await openTransfer();
    expect(await screen.findByRole('dialog', { name: 'Carry over to 2027?' })).toHaveTextContent("under the parent task's copy");
  });

  it.each([
    ['its parent is still in this year', { id: 6, parentId: 3 }, false],
    ['it moved already', { isTransfered: true }, true],
  ])('offers no transfer when %s', async (_why, over, parentMoved) => {
    mocks.detail.mockImplementation(async (id: number) =>
      id === 3 ? assignment({ id: 3, code: '26003', name: 'Parent', isTransfered: parentMoved }) : assignment(over),
    );
    renderAt((over as { id?: number }).id ?? 5);

    fireEvent.click(await screen.findByRole('button', { name: 'More actions' }));
    const menu = screen.getByRole('menu', { name: 'More actions' });
    await within(menu).findByRole('menuitem', { name: 'Copy link' });
    expect(within(menu).queryByRole('menuitem', { name: 'Carry over to next year…' })).not.toBeInTheDocument();
  });
});
