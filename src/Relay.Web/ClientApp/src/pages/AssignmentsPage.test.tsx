import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { act, fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { MemoryRouter, Route, Routes, useParams } from 'react-router';
import { ThemeProvider } from '@mui/material';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { AssignmentState, AssignmentStateFilter, ListAssignmentsSortField } from '../api/contracts';
import type { AssignmentListItem, AssignmentTreeRow, ListAssignmentsRequest } from '../api/contracts';
import { ToastProvider } from '../components/ToastProvider';
import { DepartmentContext } from '../context/department';
import { buildTheme } from '../theme';
import { formatAssignmentCode } from '../lib/format';
import { AssignmentsPage } from './AssignmentsPage';

const mocks = vi.hoisted(() => ({
  list: vi.fn(),
  listTree: vi.fn(),
  childrenOf: vi.fn(),
  subordinates: vi.fn(),
  stateCounts: vi.fn(),
  exportList: vi.fn(),
  detail: vi.fn(),
  canCreateTopLevel: vi.fn(),
}));

vi.mock('../api/clients/assignments', () => ({
  assignmentsApi: {
    list: mocks.list,
    listTree: mocks.listTree,
    childrenOf: mocks.childrenOf,
    stateCounts: mocks.stateCounts,
    exportList: mocks.exportList,
    pinned: vi.fn().mockResolvedValue([]),
    pin: vi.fn(),
    unpin: vi.fn(),
    delete: vi.fn(),
    subordinates: mocks.subordinates,
    detail: mocks.detail,
    canCreateTopLevel: mocks.canCreateTopLevel,
    canEdit: vi.fn().mockResolvedValue(true),
  },
}));
vi.mock('../components/CommentsSection', () => ({ CommentsSection: () => <div>comments</div> }));
vi.mock('../api/clients/lookups', () => ({
  categoriesApi: { forDepartment: vi.fn().mockResolvedValue([]) },
  sectionsLookupApi: { forDepartment: vi.fn().mockResolvedValue([{ id: 7, name: 'Payroll' }]) },
  tagsApi: { all: vi.fn().mockResolvedValue([]) },
  peopleApi: { search: vi.fn().mockResolvedValue([]) },
}));
vi.mock('../auth/useUser', () => ({ useUser: () => ({ data: { id: 'me', name: 'Me' } }) }));
vi.mock('../api/http', async (orig) => ({ ...(await orig<typeof import('../api/http')>()), saveBlob: vi.fn() }));
// Every drawn row formats its number: counting the calls counts the redraws of a row.
vi.mock('../lib/format', async (orig) => {
  const real = await orig<typeof import('../lib/format')>();
  return { ...real, formatAssignmentCode: vi.fn(real.formatAssignmentCode) };
});

const department = { id: 1, code: 5, departmentName: 'Department', abbreviation: 'DEP', admins: [], config: null };

function item(over: Partial<AssignmentListItem>): AssignmentListItem {
  return {
    id: 1, parentId: null, level: 0, code: '26001', name: 'Café 2027', description: '',
    state: AssignmentState.Ongoing,
    solverList: [{ guid: 's', displayName: 'Jordan Lee', username: '', email: '' }], coworkers: [],
    dateStarted: '2026-01-01', dateOfExpectedCompletion: '2099-12-31T00:00:00', sections: [], percentFinished: 60,
    category: null, departments: [], hasChildren: false, isLocked: false, isTransfered: false, canceledByAncestor: false,
    parentCode: null, parentName: null, responsible: null, linkCount: 0, ...over,
  };
}

function node(over: Partial<AssignmentTreeRow>): AssignmentTreeRow {
  return { ...item({}), depth: 0, matches: true, hidden: false, matchedInDescription: false, matchedInAttachment: false, ...over };
}

const treePage = (results: AssignmentTreeRow[], roots = 1) => ({
  results, count: roots, rootsTaken: roots, matchCount: results.filter((r) => r.matches).length,
});

function Detail() {
  return <div>detail {useParams().id}</div>;
}

function renderAt(path: string) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={client}>
      <ThemeProvider theme={buildTheme('light')}>
        <ToastProvider>
          <MemoryRouter initialEntries={[path]}>
            <DepartmentContext.Provider value={{ department, setDepartment: () => {}, canChange: false, allDepartments: [department] }}>
              <Routes>
                <Route path="/assignments" element={<AssignmentsPage />} />
                <Route path="/assignments/:id" element={<Detail />} />
              </Routes>
            </DepartmentContext.Provider>
          </MemoryRouter>
        </ToastProvider>
      </ThemeProvider>
    </QueryClientProvider>,
  );
}

/** The last list request, flat or tree: a filter turns the list into the tree of matches. */
const lastListRequest = (): ListAssignmentsRequest => {
  const order = (m: typeof mocks.list) => m.mock.invocationCallOrder.at(-1) ?? 0;
  return (order(mocks.listTree) > order(mocks.list) ? mocks.listTree : mocks.list).mock.calls.at(-1)![0];
};

describe('AssignmentsPage', () => {
  beforeEach(() => {
    window.localStorage.clear();
    mocks.list.mockReset().mockResolvedValue({ results: [item({})], count: 1 });
    mocks.listTree.mockReset().mockResolvedValue(treePage([node({})]));
    mocks.childrenOf.mockReset().mockResolvedValue([]);
    mocks.subordinates.mockReset().mockResolvedValue([]);
    mocks.stateCounts.mockReset().mockResolvedValue({ total: 9, ongoing: 5, inReview: 1, overdue: 2, completed: 3, canceled: 0 });
    mocks.exportList.mockReset().mockResolvedValue({ blob: new Blob(), fileName: 'tasks_2026.xlsx' });
    mocks.canCreateTopLevel.mockReset().mockResolvedValue(true);
    mocks.detail.mockReset().mockImplementation(async (id: number) => ({ id, state: AssignmentState.Ongoing, canCreateSubAssignment: true }));
  });

  // A top-level task is for app admins and the department's admins and position holders.
  it('offers "New task" to whoever may create a top-level task', async () => {
    renderAt('/assignments');
    expect(await screen.findByRole('link', { name: 'New task' })).toHaveAttribute('href', '/assignments/new');
  });

  it('offers no "New task" to a plain user', async () => {
    mocks.canCreateTopLevel.mockResolvedValue(false);
    renderAt('/assignments');
    await screen.findByRole('link', { name: 'Café 2027' });
    await waitFor(() => expect(mocks.canCreateTopLevel).toHaveBeenCalled());
    expect(screen.queryByRole('link', { name: 'New task' })).not.toBeInTheDocument();
  });

  it('offers no "Create sub-task" in the row menu under a task the caller may not add to', async () => {
    mocks.detail.mockImplementation(async (id: number) => ({ id, state: AssignmentState.Ongoing, canCreateSubAssignment: false }));
    renderAt('/assignments');
    fireEvent.contextMenu((await screen.findByRole('link', { name: 'Café 2027' })).closest('tr')!);
    const menu = await screen.findByRole('menu', { name: 'Actions: Café 2027' });
    await waitFor(() => expect(mocks.detail).toHaveBeenCalledWith(1));
    expect(within(menu).queryByRole('menuitem', { name: 'Create sub-task' })).not.toBeInTheDocument();
  });

  it('keeps the rows in a box of their own that also loads the next page', async () => {
    const observed: (IntersectionObserverInit | undefined)[] = [];
    vi.stubGlobal(
      'IntersectionObserver',
      class {
        constructor(_: IntersectionObserverCallback, options?: IntersectionObserverInit) {
          observed.push(options);
        }
        observe() {}
        disconnect() {}
      },
    );
    mocks.list.mockResolvedValue({ results: [item({})], count: 60 });
    renderAt('/assignments');

    const table = (await screen.findByRole('link', { name: 'Café 2027' })).closest('table')!;
    const box = table.closest('[data-table-scroll]');
    expect(box).not.toBeNull();
    expect(table).toHaveStyle({ tableLayout: 'fixed' });
    await waitFor(() => expect(observed.at(-1)?.root).toBe(box));
    vi.unstubAllGlobals();
  });

  it('"Print" loads the whole view in one request, then prints; a partial print says so', async () => {
    const print = vi.spyOn(window, 'print').mockImplementation(() => {});
    mocks.list.mockResolvedValue({ results: [item({})], count: 120 });
    renderAt('/assignments');

    await screen.findByRole('link', { name: 'Café 2027' });
    // On paper only: the rows loaded so far, out of how many.
    expect(screen.getByText('Printed 1 of 120 tasks. The Print button prints the whole list.')).toHaveClass('print-only');

    mocks.list.mockResolvedValue({ results: Array.from({ length: 120 }, (_, i) => item({ id: i + 1, code: `260${i}` })), count: 120 });
    fireEvent.click(screen.getByRole('button', { name: 'Print' }));

    // Prints only after all 120 rows render: slower than waitFor's 1 s default on a shared CI runner.
    await waitFor(() => expect(print).toHaveBeenCalledTimes(1), { timeout: 5_000 });
    expect(lastListRequest()).toMatchObject({ skip: 0, take: 120 });
    expect(screen.getByText('120 tasks')).toHaveClass('print-only');
    print.mockRestore();
  });

  it('asks for number order by default, top level, in batches of 50', async () => {
    renderAt('/assignments');

    expect(await screen.findByRole('link', { name: 'Café 2027' })).toHaveAttribute('href', '/assignments/1');
    expect(lastListRequest()).toMatchObject({
      sortBy: ListAssignmentsSortField.Code,
      take: 50,
      search: null,
      states: [],
      includeSubAssignments: false,
    });
    expect(screen.getByText('1 top-level task')).toBeInTheDocument();
  });

  it('gets all segment counts in one request and filters by a segment', async () => {
    renderAt('/assignments');

    const overdue = await screen.findByRole('radio', { name: /Overdue\s*2/ });
    expect(mocks.stateCounts).toHaveBeenCalledTimes(1);
    expect(mocks.stateCounts.mock.calls[0][0]).toMatchObject({ states: [], includeSubAssignments: true });

    fireEvent.click(overdue);
    await waitFor(() => expect(lastListRequest().states).toEqual([AssignmentStateFilter.Overdue]));
    expect(overdue).toHaveAttribute('aria-checked', 'true');

    // Canceled is a segment now, not a checkbox in Filters.
    fireEvent.click(screen.getByRole('radio', { name: /Canceled/ }));
    await waitFor(() => expect(lastListRequest().states).toEqual([AssignmentStateFilter.Canceled]));
    expect(screen.queryByText('Filters 1')).not.toBeInTheDocument();
  });

  it('restores the view it was left in, unless the link brings its own', async () => {
    window.localStorage.setItem('relay.assignments.view', 's=4');
    const { unmount } = renderAt('/assignments');
    await waitFor(() => expect(lastListRequest().states).toEqual([AssignmentStateFilter.Overdue]));
    unmount();

    renderAt('/assignments?s=1');
    await waitFor(() => expect(lastListRequest().states).toEqual([AssignmentStateFilter.Completed]));
  });

  it('a search without "Flat list" asks for the tree of matches', async () => {
    renderAt('/assignments');

    fireEvent.change(await screen.findByRole('searchbox', { name: 'Search tasks' }), { target: { value: 'audit' } });

    await waitFor(() => expect(mocks.listTree.mock.calls.at(-1)?.[0].search).toBe('audit'));
    expect(mocks.listTree.mock.calls.at(-1)![0]).toMatchObject({ skip: 0, take: 50 });
    // The segments count what the tree lists: matches at every level.
    await waitFor(() => expect(mocks.stateCounts.mock.calls.at(-1)![0]).toMatchObject({ search: 'audit', includeSubAssignments: true }));
  });

  it('with the toggle, searches all levels and says where a sub-assignment lives', async () => {
    mocks.list.mockResolvedValue({
      results: [item({ id: 5, code: '26014001', name: 'Invoice audit', parentId: 2, parentCode: '26014', parentName: 'Café Q3' })],
      count: 1,
    });
    renderAt('/assignments');

    fireEvent.click(await screen.findByRole('switch', { name: 'Flat list' }));
    fireEvent.change(screen.getByRole('searchbox', { name: 'Search tasks' }), { target: { value: 'audit' } });

    await waitFor(() => expect(lastListRequest()).toMatchObject({ search: 'audit', includeSubAssignments: true }));
    expect(await screen.findByText('in 26 014 › Café Q3')).toBeInTheDocument();
    expect(screen.getByText('1 task')).toBeInTheDocument();
    // The counts follow search, filters and the toggle: "All" is the number of rows the list has.
    await waitFor(() => expect(mocks.stateCounts.mock.calls.at(-1)![0]).toMatchObject({ search: 'audit', includeSubAssignments: true }));
  });

  it('filters by task number from Filters, on Enter', async () => {
    renderAt('/assignments');

    fireEvent.click(await screen.findByRole('button', { name: /Filters/ }));
    const field = screen.getByRole('textbox', { name: 'Task number' });
    fireEvent.change(field, { target: { value: '26 111' } });
    expect(lastListRequest().codePrefix).toBeNull();
    fireEvent.keyDown(field, { key: 'Enter' });

    await waitFor(() => expect(lastListRequest().codePrefix).toBe('26 111'));
    expect(screen.getByText('Task number: 26 111')).toBeInTheDocument();
  });

  it('shows active filters as tokens that remove themselves', async () => {
    renderAt('/assignments?ctr=7');

    const token = await screen.findByText('Section: Payroll');
    expect(lastListRequest().sections).toEqual([7]);

    fireEvent.click(within(token.closest('.MuiChip-root') as HTMLElement).getByTestId('CancelIcon'));
    await waitFor(() => expect(lastListRequest().sections).toEqual([]));
  });

  it('says an overdue assignment is overdue, in words', async () => {
    mocks.list.mockResolvedValue({ results: [item({ dateOfExpectedCompletion: '2000-01-01T00:00:00' })], count: 1 });
    renderAt('/assignments');

    const row = (await screen.findByRole('link', { name: 'Café 2027' })).closest('tr')!;
    expect(within(row).getAllByText('Overdue').length).toBeGreaterThan(0);
    expect(within(row).getAllByText(/days overdue/).length).toBeGreaterThan(0);
  });

  // The Deadline cell keeps the date on line 1 and says how late on line 2.
  it('shows an overdue deadline as the date with how late below it', async () => {
    mocks.list.mockResolvedValue({ results: [item({ dateOfExpectedCompletion: '2000-01-01T00:00:00' })], count: 1 });
    renderAt('/assignments');

    const row = (await screen.findByRole('link', { name: 'Café 2027' })).closest('tr')!;
    const cell = within(row).getByText('01/01/2000').closest('td')!;
    expect(within(cell).getByText(/^\d+ days overdue$/)).toBeInTheDocument();
    expect(cell).toHaveAttribute('title', expect.stringMatching(/^01\/01\/2000, \d+ days overdue$/));
  });

  it('opens a row on click and from the keyboard', async () => {
    renderAt('/assignments');

    const row = (await screen.findByRole('link', { name: 'Café 2027' })).closest('tr')!;
    row.focus();
    fireEvent.keyDown(row, { key: 'Enter' });

    expect(await screen.findByText('detail 1')).toBeInTheDocument();
  });

  it('focuses the search with /', async () => {
    renderAt('/assignments');
    const search = await screen.findByRole('searchbox', { name: 'Search tasks' });

    fireEvent.keyDown(document.body, { key: '/' });
    expect(search).toHaveFocus();
  });

  it('selects only when asked, and exports just the selection on the server', async () => {
    renderAt('/assignments');
    await screen.findByRole('link', { name: 'Café 2027' });
    expect(screen.queryByRole('checkbox', { name: /Select 26 001/ })).not.toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'Select' }));
    fireEvent.click(screen.getByRole('checkbox', { name: 'Select 26 001' }));
    expect(screen.getByText(/1 item selected/)).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'Export selected' }));
    await waitFor(() => expect(mocks.exportList).toHaveBeenCalled());
    expect(mocks.exportList.mock.calls[0][0]).toMatchObject({ ids: [1], includeSubAssignments: false });

    fireEvent.click(screen.getByRole('button', { name: 'Done' }));
    expect(screen.queryByRole('checkbox', { name: 'Select 26 001' })).not.toBeInTheDocument();
  });

  it('offers the row menu on right-click', async () => {
    renderAt('/assignments');
    const row = (await screen.findByRole('link', { name: 'Café 2027' })).closest('tr')!;

    fireEvent.contextMenu(row);

    const menu = await screen.findByRole('menu', { name: 'Actions: Café 2027' });
    for (const item of ['Open in new tab', 'Pin', 'Copy link', 'Copy number'])
      expect(within(menu).getByRole('menuitem', { name: item })).toBeInTheDocument();
    expect(within(menu).getByRole('menuitem', { name: 'Show hierarchy' })).toHaveAttribute('href', '/assignments/1/hierarchy');
    expect(await within(menu).findByRole('menuitem', { name: 'Create sub-task' })).toHaveAttribute('href', '/assignments/new?parentId=1');
  });

  describe('the tree of matches', () => {
    // Café › Invoices › Records audit: only the level-3 task matches "audit".
    const deep = () => [
      node({ id: 1, code: '26001', name: 'Café', matches: false, hasChildren: true }),
      node({ id: 2, parentId: 1, code: '26001001', name: 'Faktury', depth: 1, matches: false, hasChildren: true }),
      node({ id: 3, parentId: 2, code: '26001001001', name: 'Records audit', depth: 2 }),
    ];

    it('opens the path to a deep match, mutes its ancestors and marks the search', async () => {
      mocks.listTree.mockResolvedValue(treePage(deep()));
      renderAt('/assignments?q=audit');

      const match = await screen.findByRole('link', { name: 'Records audit' });
      expect(within(match).getByText('audit').tagName).toBe('MARK');
      expect(match).toHaveStyle({ fontWeight: '500' });
      expect(screen.getByRole('link', { name: 'Café' })).toHaveStyle({ fontWeight: '400' });
      expect(screen.getByRole('link', { name: 'Faktury' })).toHaveStyle({ fontWeight: '400' });
      expect(screen.getAllByRole('button', { name: 'Collapse sub-tasks' })).toHaveLength(2);
      expect(screen.getByText('1 matching task')).toBeInTheDocument();
    });

    it('marks a number without its spaces and says when the match is in the description', async () => {
      mocks.listTree.mockResolvedValue(treePage([node({ code: '26001', name: 'Café' }), node({ id: 2, code: '26002', name: 'Plan', matchedInDescription: true })], 2));
      renderAt('/assignments?q=6001');

      const code = await screen.findByText('6 001');
      expect(code.tagName).toBe('MARK');
      expect(code.parentElement).toHaveTextContent('26 001');
      expect(screen.getByText('match in description')).toBeInTheDocument();
    });

    it('keeps the place of an ancestor the reader may not open, without its name or number', async () => {
      mocks.listTree.mockResolvedValue(treePage([
        node({ id: 9, code: '', name: '', matches: false, hidden: true, hasChildren: true }),
        node({ id: 10, parentId: 9, code: '26005001', name: 'Secret audit', depth: 1 }),
      ]));
      renderAt('/assignments?q=audit');

      expect(await screen.findByRole('link', { name: 'Secret audit' })).toBeInTheDocument();
      const placeholder = screen.getByText("Task you don't have access to").closest('tr')!;
      expect(within(placeholder).queryByRole('link')).not.toBeInTheDocument();
      expect(placeholder).not.toHaveAttribute('data-row-id');
    });

    it('opening a node by hand shows every child, the ones the search did not bring muted', async () => {
      mocks.listTree.mockResolvedValue(treePage([node({ id: 1, code: '26001', name: 'Budget audit', hasChildren: true })]));
      mocks.subordinates.mockResolvedValue([item({ id: 4, parentId: 1, code: '26001001', name: 'Statement' })]);
      renderAt('/assignments?q=audit');

      fireEvent.click(await screen.findByRole('button', { name: 'Expand sub-tasks' }));

      expect(await screen.findByRole('link', { name: 'Statement' })).toHaveStyle({ fontWeight: '400' });
      expect(mocks.subordinates).toHaveBeenCalledWith(1);
    });

    it('"Collapse a level" closes the deepest open level; "Expand a level" opens every closed node in one request', async () => {
      mocks.listTree.mockResolvedValue(treePage(deep()));
      mocks.childrenOf.mockImplementation(async (ids: number[]) =>
        ids.includes(2)
          ? [item({ id: 3, parentId: 2, code: '26001001001', name: 'Records audit' }), item({ id: 5, parentId: 2, code: '26001001002', name: 'Credit notes' })]
          : []);
      renderAt('/assignments?q=audit');
      await screen.findByRole('link', { name: 'Records audit' });

      fireEvent.click(screen.getByRole('button', { name: 'Collapse a level' }));
      await waitFor(() => expect(screen.queryByRole('link', { name: 'Records audit' })).not.toBeInTheDocument());
      expect(screen.getByRole('link', { name: 'Faktury' })).toBeInTheDocument();

      fireEvent.click(screen.getByRole('button', { name: 'Expand a level' }));
      expect(await screen.findByRole('link', { name: 'Credit notes' })).toHaveStyle({ fontWeight: '400' });
      expect(screen.getByRole('link', { name: 'Records audit' })).toBeInTheDocument();
      expect(mocks.childrenOf).toHaveBeenCalledTimes(1);
      expect(mocks.childrenOf).toHaveBeenCalledWith([2], department.id);
    });

    // The unfiltered "All" has the level buttons; nothing was searched, so nothing is muted.
    it('the unfiltered "All" has the level buttons and opens children inline, not muted', async () => {
      mocks.list.mockResolvedValue({ results: [item({ id: 1, name: 'Café', hasChildren: true })], count: 1 });
      mocks.childrenOf.mockResolvedValue([item({ id: 4, parentId: 1, level: 1, code: '26001001', name: 'Statement' })]);
      renderAt('/assignments');
      await screen.findByRole('link', { name: 'Café' });

      expect(screen.getByText('1 top-level task')).toBeInTheDocument();
      expect(mocks.listTree).not.toHaveBeenCalled();
      fireEvent.click(screen.getByRole('button', { name: 'Expand a level' }));

      expect(await screen.findByRole('link', { name: 'Statement' })).toHaveStyle({ fontWeight: '500' });
      expect(mocks.childrenOf).toHaveBeenCalledWith([1], department.id);

      fireEvent.click(screen.getByRole('button', { name: 'Collapse a level' }));
      await waitFor(() => expect(screen.queryByRole('link', { name: 'Statement' })).not.toBeInTheDocument());
      expect(screen.getByRole('link', { name: 'Café' })).toBeInTheDocument();
    });

    // The long-list rule holds in the plain tree too: past 20 children they scroll in their own box.
    it('the unfiltered "All" opens a row with many children into a box, and the level buttons stop at it', async () => {
      mocks.list.mockResolvedValue({ results: [item({ id: 1, name: 'Café', hasChildren: true })], count: 1 });
      const many = Array.from({ length: 21 }, (_, i) =>
        item({ id: 100 + i, parentId: 1, level: 1, code: `26001${String(i + 1).padStart(3, '0')}`, name: `Item ${i + 1}`, hasChildren: true }),
      );
      mocks.childrenOf.mockResolvedValue(many);
      renderAt('/assignments');
      await screen.findByRole('link', { name: 'Café' });

      fireEvent.click(screen.getByRole('button', { name: 'Expand a level' }));
      const box = await screen.findByRole('region', { name: 'Sub-tasks: Café (21)' });
      expect(within(box).getByRole('link', { name: 'Item 21' })).toBeInTheDocument();
      // The box is its own table: nothing in it is a closed node of this tree.
      await waitFor(() => expect(screen.getByRole('button', { name: 'Expand a level' })).toBeDisabled());
    });

    it('"Flat list" has no level buttons', async () => {
      renderAt('/assignments?sub=1');
      await screen.findByRole('link', { name: 'Café 2027' });
      expect(screen.queryByRole('button', { name: 'Expand a level' })).not.toBeInTheDocument();
    });

    it('exports the matches at every level', async () => {
      renderAt('/assignments?q=audit');
      await screen.findByRole('link', { name: 'Café 2027' });

      fireEvent.click(screen.getByRole('button', { name: 'Select' }));
      fireEvent.click(screen.getByRole('checkbox', { name: 'Select 26 001' }));
      fireEvent.click(screen.getByRole('button', { name: 'Export selected' }));

      await waitFor(() => expect(mocks.exportList).toHaveBeenCalled());
      expect(mocks.exportList.mock.calls[0][0].filters).toMatchObject({ search: 'audit', includeSubAssignments: true });
    });
  });

  it('offers no new sub-task under a completed assignment, as Detail does not', async () => {
    mocks.list.mockResolvedValue({ results: [item({ state: AssignmentState.Completed })], count: 1 });
    renderAt('/assignments');
    fireEvent.contextMenu((await screen.findByRole('link', { name: 'Café 2027' })).closest('tr')!);

    const menu = await screen.findByRole('menu', { name: 'Actions: Café 2027' });
    expect(within(menu).getByRole('menuitem', { name: 'Show hierarchy' })).toBeInTheDocument();
    expect(within(menu).queryByRole('menuitem', { name: 'Create sub-task' })).not.toBeInTheDocument();
  });
});

describe('AssignmentsPage inspector (wide screens)', () => {
  const detail = (id: number, name: string) => ({
    id, parentId: null, level: 0, code: `2600${id}`, name, year: 2026, state: AssignmentState.Ongoing,
    dateStarted: '2026-01-01', dateOfExpectedCompletion: '2099-12-31T00:00:00',
    percentFinished: 60, category: null, description: '<p>Task description</p>', sections: [], owner: null,
    solverList: [{ guid: 's', displayName: 'Jordan Lee', username: '', email: '' }],
    createdBy: { guid: 'c', displayName: 'Ada Author', username: '', email: '' },
    coworkers: [], informed: [], dateClosed: null, departments: [], tags: [], isLocked: false, lockedAtUtc: null,
    lockedBy: null, rowVersion: 'AA==', canReadAttachments: true, canCreateSubAssignment: true,
  });

  beforeEach(() => {
    window.localStorage.clear();
    // MUI reads breakpoints through matchMedia; report a wide window.
    vi.stubGlobal('matchMedia', (query: string) => ({
      matches: /min-width/.test(query), media: query, onchange: null,
      addEventListener: () => {}, removeEventListener: () => {}, addListener: () => {}, removeListener: () => {}, dispatchEvent: () => false,
    }));
    mocks.list.mockReset().mockResolvedValue({
      results: [item({ id: 1, name: 'Café 2027' }), item({ id: 2, code: '26002', name: 'Stock audit' })],
      count: 2,
    });
    mocks.stateCounts.mockReset().mockResolvedValue({ total: 2, ongoing: 2, inReview: 0, overdue: 0, completed: 0, canceled: 0 });
    mocks.detail.mockReset().mockImplementation(async (id: number) => detail(id, id === 1 ? 'Café 2027' : 'Stock audit'));
  });

  afterEach(() => vi.unstubAllGlobals());

  it('opens the assignment beside the list, with the full page one click away', async () => {
    renderAt('/assignments');
    fireEvent.click(await screen.findByRole('link', { name: 'Café 2027' }));

    const panel = await screen.findByRole('region', { name: 'Task preview' });
    expect(await within(panel).findByRole('heading', { name: 'Café 2027' })).toBeInTheDocument();
    expect(within(panel).getByText('Task description')).toBeInTheDocument();
    expect(within(panel).getByRole('link', { name: 'Detail' })).toHaveAttribute('href', '/assignments/1');
    // Next to Pin: Hierarchy and a new sub-task.
    expect(within(panel).getByRole('link', { name: 'Task hierarchy' })).toHaveAttribute('href', '/assignments/1/hierarchy');
    expect(within(panel).getByRole('link', { name: 'Create sub-task' })).toHaveAttribute('href', '/assignments/new?parentId=1');
    // Started right before Deadline, as on the detail page.
    const order = [...panel.querySelectorAll('dt')].map((dt) => dt.textContent);
    expect(order.indexOf('Started')).toBeGreaterThan(-1);
    expect(order.indexOf('Started')).toBe(order.indexOf('Deadline') - 1);
    // The list stays.
    expect(screen.getByRole('link', { name: 'Stock audit' })).toBeInTheDocument();
  });

  it('marks the row it shows, and opening one redraws that row, not the rest of the list', async () => {
    renderAt('/assignments');
    const other = (await screen.findByRole('link', { name: 'Stock audit' })).closest('tr')!;
    const drawsOfOther = () => vi.mocked(formatAssignmentCode).mock.calls.filter(([code]) => code === '26002').length;
    const before = drawsOfOther();

    fireEvent.click(screen.getByRole('link', { name: 'Café 2027' }));
    const panel = await screen.findByRole('region', { name: 'Task preview' });
    await within(panel).findByRole('heading', { name: 'Café 2027' });
    // The inspector has loaded its sub-tasks too, which once redrew the whole list.
    await waitFor(() => expect(mocks.subordinates).toHaveBeenCalledWith(1));

    expect(screen.getByRole('link', { name: 'Café 2027' }).closest('tr')).toHaveAttribute('aria-current', 'true');
    expect(other).not.toHaveAttribute('aria-current');
    expect(drawsOfOther()).toBe(before);
  });

  it('keeps focus on the row after a click on the name, so arrows continue from there', async () => {
    renderAt('/assignments');
    const link = await screen.findByRole('link', { name: 'Café 2027' });
    fireEvent.click(link);
    expect(link.closest('tr')).toHaveFocus();
  });

  it('follows the keyboard: ↓ shows the next assignment, Esc closes and returns to the row', async () => {
    renderAt('/assignments?i=1');
    const panel = await screen.findByRole('region', { name: 'Task preview' });
    await within(panel).findByRole('heading', { name: 'Café 2027' });

    const first = screen.getByRole('link', { name: 'Café 2027' }).closest('tr')!;
    first.focus();
    fireEvent.keyDown(first, { key: 'ArrowDown' });
    expect(await within(await screen.findByRole('region', { name: 'Task preview' })).findByRole('heading', { name: 'Stock audit' })).toBeInTheDocument();

    fireEvent.keyDown(document.body, { key: 'Escape' });
    await waitFor(() => expect(screen.queryByRole('region', { name: 'Task preview' })).not.toBeInTheDocument());
  });

  it('floats over the list by default: the list keeps its columns', async () => {
    renderAt('/assignments?i=1');
    await screen.findByRole('region', { name: 'Task preview' });
    expect(screen.getByRole('button', { name: 'Dock panel' })).toHaveAttribute('aria-pressed', 'false');
  });

  it('docked: an empty pane waits for a pick, and the choice is remembered', async () => {
    renderAt('/assignments');
    expect(screen.queryByRole('region', { name: 'Task preview' })).not.toBeInTheDocument();

    fireEvent.click(await screen.findByRole('link', { name: 'Café 2027' }));
    fireEvent.click(await screen.findByRole('button', { name: 'Dock panel' }));
    expect(window.localStorage.getItem('relay.inspector.docked')).toBe('1');

    fireEvent.keyDown(document.body, { key: 'Escape' });
    const pane = await screen.findByRole('region', { name: 'Task preview' });
    expect(within(pane).getByText(/Pick a task in the list/)).toBeInTheDocument();

    fireEvent.click(within(pane).getByRole('button', { name: 'Undock panel' }));
    await waitFor(() => expect(screen.queryByRole('region', { name: 'Task preview' })).not.toBeInTheDocument());
  });

  it('docked, still prints every column: the paper has no inspector', async () => {
    renderAt('/assignments');
    const solverHeader = () => screen.queryByRole('columnheader', { name: 'Solver' });
    fireEvent.click(await screen.findByRole('link', { name: 'Café 2027' }));
    fireEvent.click(await screen.findByRole('button', { name: 'Dock panel' }));
    await waitFor(() => expect(solverHeader()).not.toBeInTheDocument());

    window.dispatchEvent(new Event('beforeprint'));
    expect(solverHeader()).toBeInTheDocument();

    act(() => {
      window.dispatchEvent(new Event('afterprint'));
    });
    expect(solverHeader()).not.toBeInTheDocument();
  });
});

describe('AssignmentsPage inspector (narrow screens)', () => {
  it('goes to the full page instead', async () => {
    window.localStorage.clear();
    mocks.list.mockReset().mockResolvedValue({ results: [item({})], count: 1 });
    mocks.stateCounts.mockReset().mockResolvedValue({ total: 1, ongoing: 1, inReview: 0, overdue: 0, completed: 0, canceled: 0 });
    renderAt('/assignments?i=1');

    expect(await screen.findByRole('link', { name: 'Café 2027' })).toBeInTheDocument();
    expect(screen.queryByRole('region', { name: 'Task preview' })).not.toBeInTheDocument();

    fireEvent.click(screen.getByRole('link', { name: 'Café 2027' }));
    expect(await screen.findByText('detail 1')).toBeInTheDocument();
  });
});
