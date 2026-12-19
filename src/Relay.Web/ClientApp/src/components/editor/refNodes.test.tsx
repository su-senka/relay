import { beforeEach, describe, expect, it, vi } from 'vitest';
import { act, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { ThemeProvider } from '@mui/material';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { MemoryRouter } from 'react-router';
import { AssignmentState } from '../../api/contracts';
import { buildTheme } from '../../theme';
import { RichTextEditor } from '../RichTextEditor';

// the stored format survives the editor, and # inserts a reference.
const mocks = vi.hoisted(() => ({ lookup: vi.fn(), mentionCandidates: vi.fn(), resolve: vi.fn(), search: vi.fn(), onChange: vi.fn() }));
vi.mock('../../api/clients/assignments', () => ({ assignmentsApi: { lookup: mocks.lookup, mentionCandidates: mocks.mentionCandidates } }));
vi.mock('../../api/clients/refs', () => ({ refsApi: { resolve: mocks.resolve } }));
vi.mock('../../api/clients/lookups', () => ({ peopleApi: { search: mocks.search } }));
vi.mock('../../auth/useUser', () => ({ useUser: () => ({ data: { id: 'me' } }) }));
vi.mock('../../hooks/useMyDepartment', () => ({ useMyDepartment: () => ({ data: { id: 1, code: 1000 } }) }));
vi.mock('../../context/department', () => ({ useChosenDepartment: () => ({ data: { id: 3 }, isPending: false }) }));

// Inserting a chip scrolls the caret into view, which jsdom can't measure.
const noRects = () => ({ length: 0, item: () => null, [Symbol.iterator]: [][Symbol.iterator] }) as unknown as DOMRectList;
const emptyRect = () => new DOMRect(0, 0, 0, 0);
for (const proto of [Range.prototype, Element.prototype] as { getClientRects?: unknown; getBoundingClientRect?: unknown }[]) {
  proto.getClientRects ??= noRects;
  proto.getBoundingClientRect ??= emptyRect;
}

const GUID = '7c9e6679-7425-40de-944b-e07fc1f90ae7';
const STORED = `<p>see <span data-ref="assignment" data-id="5">#26 001 004</span> and <span data-ref="person" data-id="${GUID}">@Sam Carter</span></p>`;

function editor(value: string, assignmentId?: number) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={client}>
      <ThemeProvider theme={buildTheme('light')}>
        <MemoryRouter>
          <RichTextEditor value={value} onChange={mocks.onChange} assignmentId={assignmentId} />
        </MemoryRouter>
      </ThemeProvider>
    </QueryClientProvider>,
  );
}

type Tiptap = { commands: { insertContent: (c: string) => boolean; focus: (p?: string) => boolean }; getHTML: () => string };
const tiptap = () => (screen.getByRole('textbox') as HTMLElement & { editor: Tiptap }).editor;

describe('reference nodes', () => {
  beforeEach(() => {
    mocks.onChange.mockReset();
    mocks.resolve.mockReset().mockResolvedValue({ assignments: [{ id: 5, visible: true, code: '26001004', name: 'Podklady', state: AssignmentState.Ongoing }] });
    mocks.lookup.mockReset().mockResolvedValue([
      { id: 9, code: '26001', name: 'Café', state: AssignmentState.Ongoing, dateOfExpectedCompletion: '2099-01-01T00:00:00Z', year: 2026, departmentAbbreviation: 'FIN', canceledByAncestor: false },
      { id: 10, code: '26001002', name: 'Café – part', state: AssignmentState.Ongoing, dateOfExpectedCompletion: '2099-01-01T00:00:00Z', year: 2026, departmentAbbreviation: 'FIN', canceledByAncestor: false },
    ]);
    mocks.mentionCandidates.mockReset().mockResolvedValue([]);
  });

  it('keeps the stored format as it is', () => {
    editor(STORED);
    expect(tiptap().getHTML()).toBe(STORED);
  });

  it('typing # and a number offers tasks; Enter inserts the first as a reference', async () => {
    editor('<p></p>');
    await act(async () => {
      tiptap().commands.focus('end');
      tiptap().commands.insertContent('#26');
    });

    const list = await screen.findByRole('listbox', { name: 'Tasks' }, { timeout: 2000 });
    expect(list).toHaveTextContent('Café');
    expect(mocks.lookup).toHaveBeenCalledWith('26', 3, undefined);

    fireEvent.keyDown(screen.getByRole('textbox'), { key: 'ArrowDown' });
    fireEvent.keyDown(screen.getByRole('textbox'), { key: 'Enter' });

    await waitFor(() => expect(tiptap().getHTML()).toContain('<span data-ref="assignment" data-id="10">#26 001 002</span>'));
    await waitFor(() => expect(screen.queryByRole('listbox')).toBeNull());
  });

  it('# searches only the sidebar department and never offers the task being written in', async () => {
    editor('<p></p>', 7);
    await act(async () => {
      tiptap().commands.focus('end');
      tiptap().commands.insertContent('#Roz');
    });

    await screen.findByRole('listbox', { name: 'Tasks' }, { timeout: 2000 });
    expect(mocks.lookup).toHaveBeenCalledWith('Roz', 3, 7);
  });

  it('Esc closes the list and leaves the text', async () => {
    editor('<p></p>');
    await act(async () => {
      tiptap().commands.focus('end');
      tiptap().commands.insertContent('#26');
    });
    await screen.findByRole('listbox', { name: 'Tasks' }, { timeout: 2000 });

    fireEvent.keyDown(screen.getByRole('textbox'), { key: 'Escape' });

    await waitFor(() => expect(screen.queryByRole('listbox')).toBeNull());
    expect(tiptap().getHTML()).toBe('<p>#26</p>');
  });

  it('resolves all # chips of the editor in one request', async () => {
    editor('<p><span data-ref="assignment" data-id="5">#a</span> <span data-ref="assignment" data-id="6">#b</span> <span data-ref="assignment" data-id="5">#a</span></p>');

    expect(await screen.findAllByText('Podklady')).toHaveLength(2);
    expect(mocks.resolve).toHaveBeenCalledTimes(1);
    expect(mocks.resolve).toHaveBeenCalledWith({ assignmentIds: [5, 6] });
  });

  it('# alone asks for a number or title, without a request', async () => {
    editor('<p></p>');
    await act(async () => {
      tiptap().commands.focus('end');
      tiptap().commands.insertContent('#');
    });

    expect(await screen.findByText('Type a task number or name')).toBeInTheDocument();
    expect(mocks.lookup).not.toHaveBeenCalled();
  });

  it('@ on a task offers its people at once and says who will join Informed', async () => {
    mocks.mentionCandidates.mockResolvedValue([
      { guid: GUID, displayName: 'Sam Carter', email: 'jan@example.com', isParticipant: true },
      { guid: '11111111-1111-1111-1111-111111111111', displayName: 'Alex Reed', email: 'petr@example.com', isParticipant: false },
    ]);
    editor('<p></p>', 5);
    await act(async () => {
      tiptap().commands.focus('end');
      tiptap().commands.insertContent('@');
    });

    const list = await screen.findByRole('listbox', { name: 'People' }, { timeout: 2000 });
    expect(mocks.mentionCandidates).toHaveBeenCalledWith(5, '');
    expect(list).toHaveTextContent('on the task');
    expect(list).toHaveTextContent('Will be added as Informed');

    fireEvent.keyDown(screen.getByRole('textbox'), { key: 'Enter' });
    await waitFor(() => expect(tiptap().getHTML()).toContain(`<span data-ref="person" data-id="${GUID}">@Sam Carter</span>`));
  });

  it('@ on New task searches the directory without the signed-in user and no captions', async () => {
    mocks.search.mockResolvedValue([
      { guid: 'ME', displayName: 'Me Myself', email: 'me@example.com', username: '' },
      { guid: GUID, displayName: 'Sam Carter', email: 'jan@example.com', username: '' },
    ]);
    editor('<p></p>');
    await act(async () => {
      tiptap().commands.focus('end');
      tiptap().commands.insertContent('@ja');
    });

    const list = await screen.findByRole('listbox', { name: 'People' }, { timeout: 2000 });
    await waitFor(() => expect(list).toHaveTextContent('Sam Carter'));
    expect(mocks.search).toHaveBeenCalledWith('ja', 8, 1000);
    expect(list).not.toHaveTextContent('Me Myself');
    expect(list).not.toHaveTextContent('on the task');
    expect(list).not.toHaveTextContent('Informed');
  });

  it('does not open after a letter: an e-mail address stays text', async () => {
    editor('<p></p>', 5);
    await act(async () => {
      tiptap().commands.focus('end');
      tiptap().commands.insertContent('jan@pp');
    });
    await new Promise((r) => setTimeout(r, 400));

    expect(screen.queryByRole('listbox')).toBeNull();
    expect(mocks.mentionCandidates).not.toHaveBeenCalled();
  });
});
