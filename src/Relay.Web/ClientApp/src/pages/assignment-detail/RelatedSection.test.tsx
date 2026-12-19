import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { MemoryRouter } from 'react-router';
import { ThemeProvider } from '@mui/material';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { AssignmentState, type AssignmentDetail, type AssignmentLink, type LinkedAssignment } from '../../api/contracts';
import { ApiError } from '../../api/http';
import { LinkMark } from '../../components/AssignmentLinks';
import { ToastProvider } from '../../components/ToastProvider';
import { buildTheme } from '../../theme';
import { RelatedSection } from './RelatedSection';

const mocks = vi.hoisted(() => ({
  links: vi.fn(),
  addLink: vi.fn(),
  removeLink: vi.fn(),
  linkCandidates: vi.fn(),
}));

vi.mock('../../api/clients/assignments', () => ({ assignmentsApi: mocks }));

const task = { id: 5, name: 'Café Q3', code: '1000 26 014', year: 2026 } as AssignmentDetail;

const linked = (over: Partial<LinkedAssignment> = {}): LinkedAssignment => ({
  id: 9, code: '1000 26 020', name: 'Equipment purchase', state: AssignmentState.Ongoing,
  dateOfExpectedCompletion: '2099-12-31T00:00:00', year: 2026, departmentAbbreviation: 'FIN', canceledByAncestor: false, ...over,
});

function renderSection(editable = true) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={client}>
      <ThemeProvider theme={buildTheme('light')}>
        <ToastProvider>
          <MemoryRouter>
            <RelatedSection assignment={task} editable={editable} />
          </MemoryRouter>
        </ToastProvider>
      </ThemeProvider>
    </QueryClientProvider>,
  );
}

describe('Related tasks', () => {
  beforeEach(() => vi.resetAllMocks());

  it('names a linked task by its number and name, with the Department and year only where they differ', async () => {
    mocks.links.mockResolvedValue([
      { id: 1, target: linked() },
      { id: 2, target: linked({ id: 10, code: '2000 25 004', name: "Last year's plan", year: 2025, departmentAbbreviation: 'RND' }) },
    ] satisfies AssignmentLink[]);
    renderSection();

    expect(await screen.findByRole('link', { name: 'Equipment purchase' })).toHaveAttribute('href', '/assignments/9');
    expect(screen.getByText('1000 26 020 · Ongoing')).toBeInTheDocument();
    expect(screen.getByText('2000 25 004 · RND · rok 2025 · Ongoing')).toBeInTheDocument();
    expect(screen.getByText('Related tasks (2)')).toBeInTheDocument();
  });

  it('shows a task the reader may not open as a stub, nothing more', async () => {
    mocks.links.mockResolvedValue([{ id: 3, target: null }]);
    renderSection(false);

    expect(await screen.findByText('Related task you don\'t have access to')).toBeInTheDocument();
    expect(screen.queryByRole('link')).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /Remove souvislost/ })).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Add' })).not.toBeInTheDocument();
  });

  it('removes a link at once and offers it back in the toast', async () => {
    mocks.links.mockResolvedValue([{ id: 1, target: linked() }]);
    mocks.removeLink.mockResolvedValue([]);
    mocks.addLink.mockResolvedValue([{ id: 4, target: linked() }]);
    renderSection();

    fireEvent.click(await screen.findByRole('button', { name: 'Remove link: Equipment purchase' }));
    await waitFor(() => expect(mocks.removeLink).toHaveBeenCalledWith(5, 1));
    expect(await screen.findByText('The task has no related tasks.')).toBeInTheDocument();

    fireEvent.click(await screen.findByRole('button', { name: 'Undo' }));
    await waitFor(() => expect(mocks.addLink).toHaveBeenCalledWith(5, 9));
    expect(await screen.findByRole('link', { name: 'Equipment purchase' })).toBeInTheDocument();
  });

  it('adds a task picked by name or number and says when the two are already linked', async () => {
    mocks.links.mockResolvedValue([]);
    mocks.linkCandidates.mockResolvedValue([linked()]);
    mocks.addLink.mockRejectedValueOnce(new ApiError(400, 'These tasks are already related.'));
    mocks.addLink.mockResolvedValueOnce([{ id: 1, target: linked() }]);
    renderSection();

    fireEvent.click(await screen.findByRole('button', { name: 'Add' }));
    const dialog = await screen.findByRole('dialog', { name: 'Add related task' });
    fireEvent.change(within(dialog).getByRole('combobox', { name: 'Task' }), { target: { value: 'purchase' } });
    await waitFor(() => expect(mocks.linkCandidates).toHaveBeenCalledWith(5, 'purchase'));
    fireEvent.click(await screen.findByRole('option', { name: /Equipment purchase/ }));

    fireEvent.click(within(dialog).getByRole('button', { name: 'Add' }));
    expect(await within(dialog).findByText('These tasks are already related.')).toBeInTheDocument();

    fireEvent.click(within(dialog).getByRole('button', { name: 'Add' }));
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(mocks.addLink).toHaveBeenLastCalledWith(5, 9);
    expect(await screen.findByText('Link added.')).toBeInTheDocument();
  });

  it('a list row says how many tasks it is linked with', () => {
    render(<LinkMark count={3} />);
    expect(screen.getByRole('img', { name: '3 related tasks' })).toHaveTextContent('3');
    const { container } = render(<LinkMark count={0} />);
    expect(container).toBeEmptyDOMElement();
  });
});
