import { beforeEach, describe, expect, it, vi } from 'vitest';
import { act, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { ThemeProvider } from '@mui/material';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { buildTheme } from '../theme';
import { CommentsSection } from './CommentsSection';

const mocks = vi.hoisted(() => ({ add: vi.fn(), forAssignment: vi.fn(), remove: vi.fn(), user: vi.fn() }));

vi.mock('../api/clients/comments', () => ({ commentsApi: mocks }));
vi.mock('../auth/useUser', () => ({ useUser: () => mocks.user() }));
vi.mock('../hooks/useProfilePhoto', () => ({ useProfilePhotoVersions: () => ({ data: {} }) }));

const loaded = () => ({ data: { id: 'me', name: 'Me' }, isPending: false });
const KEY = 'relay.draft.comment.me.5';

function renderSection() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={client}>
      <ThemeProvider theme={buildTheme('light')}>
        <CommentsSection assignmentId={5} />
      </ThemeProvider>
    </QueryClientProvider>,
  );
}

const editorEl = () => screen.getByRole('textbox');

/** Types through the Tiptap editor, which it hangs on its DOM element (jsdom has no real typing). */
async function typeText(text: string) {
  const el = editorEl() as HTMLElement & { editor: { commands: { insertContent: (c: string) => boolean } } };
  await act(async () => {
    el.editor.commands.insertContent(text);
  });
}

describe('CommentsSection', () => {
  beforeEach(() => {
    mocks.forAssignment.mockReset().mockResolvedValue({ comments: [] });
    mocks.add.mockReset().mockResolvedValue({});
    mocks.remove.mockReset();
    mocks.user.mockReset().mockImplementation(loaded);
    localStorage.clear();
  });

  it('sends with Ctrl+Enter, and plain Enter does not send', async () => {
    renderSection();
    await screen.findByText('No comments yet.');
    await typeText('Hello');
    await waitFor(() => expect(screen.getByRole('button', { name: /Add comment/ })).toBeEnabled());

    fireEvent.keyDown(editorEl(), { key: 'Enter', code: 'Enter' });
    expect(mocks.add).not.toHaveBeenCalled();
    // Plain Enter made a new paragraph instead of sending.
    await waitFor(() => expect(editorEl().querySelectorAll('p')).toHaveLength(2));

    fireEvent.keyDown(editorEl(), { key: 'Enter', code: 'Enter', ctrlKey: true });
    await waitFor(() => expect(mocks.add).toHaveBeenCalledTimes(1));
    expect(mocks.add.mock.calls[0][0]).toMatchObject({ assignmentId: 5, text: expect.stringContaining('<p>Hello</p>'), authorGuid: 'me' });
    // The empty line Enter left at the end is not sent.
    expect(mocks.add.mock.calls[0][0].text).toBe('<p>Hello</p>');
  });

  it('does not send an empty comment on Ctrl+Enter', async () => {
    renderSection();
    await screen.findByText('No comments yet.');

    fireEvent.keyDown(editorEl(), { key: 'Enter', code: 'Enter', ctrlKey: true });

    await new Promise((r) => setTimeout(r, 30));
    expect(mocks.add).not.toHaveBeenCalled();
  });

  it('restores a draft once the user has loaded, and mounts no editor before', async () => {
    localStorage.setItem(KEY, JSON.stringify({ html: '<p>Half written</p>', savedAt: Date.now() }));
    mocks.user.mockReturnValue({ data: undefined, isPending: true });
    const view = renderSection();
    expect(screen.queryByRole('textbox')).not.toBeInTheDocument();

    mocks.user.mockImplementation(loaded);
    view.rerender(
      <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
        <ThemeProvider theme={buildTheme('light')}>
          <CommentsSection assignmentId={5} />
        </ThemeProvider>
      </QueryClientProvider>,
    );

    expect(await screen.findByText('Half written')).toBeInTheDocument();
    expect(screen.getByText('Draft saved')).toBeInTheDocument();
  });

  it('keeps what is typed as a draft, and drops it once the comment is sent', async () => {
    renderSection();
    await screen.findByText('No comments yet.');
    expect(screen.queryByText('Draft saved')).not.toBeInTheDocument();

    await typeText('Hello');
    await waitFor(() => expect(JSON.parse(localStorage.getItem(KEY) ?? 'null')?.html).toBe('<p>Hello</p>'), { timeout: 2000 });
    expect(await screen.findByText('Draft saved')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: /Add comment/ }));
    await waitFor(() => expect(mocks.add).toHaveBeenCalledTimes(1));
    await waitFor(() => expect(localStorage.getItem(KEY)).toBeNull());
    expect(screen.queryByText('Draft saved')).not.toBeInTheDocument();
  });
});
