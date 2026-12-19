import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router';
import { ThemeProvider } from '@mui/material';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { ApiError } from '../api/http';
import { buildTheme } from '../theme';
import { AttachmentEditorPage } from './AttachmentEditorPage';

const mocks = vi.hoisted(() => ({ editSession: vi.fn(), download: vi.fn() }));
vi.mock('../api/clients/attachments', () => ({ attachmentsApi: { editSession: mocks.editSession, download: mocks.download } }));

function renderAt(id: number, mode: 'edit' | 'view' = 'edit') {
  render(
    <QueryClientProvider client={new QueryClient()}>
      <ThemeProvider theme={buildTheme('light')}>
        <MemoryRouter initialEntries={[`/attachments/${id}/${mode}`]}>
          <Routes>
            <Route path="/attachments/:id/edit" element={<AttachmentEditorPage />} />
            <Route path="/attachments/:id/view" element={<AttachmentEditorPage mode="view" />} />
          </Routes>
        </MemoryRouter>
      </ThemeProvider>
    </QueryClientProvider>,
  );
}

describe('AttachmentEditorPage', () => {
  beforeEach(() => {
    mocks.editSession.mockReset();
    mocks.download.mockReset();
  });

  it('names the document in a title bar and posts the session to the editor', async () => {
    const submit = vi.spyOn(HTMLFormElement.prototype, 'submit').mockImplementation(() => {});
    mocks.editSession.mockResolvedValue({ actionUrl: 'https://office/edit', accessToken: 't', accessTokenTtl: 1, fileName: 'Plan.docx' });
    renderAt(3);

    expect(await screen.findByRole('heading', { level: 1, name: 'Plan.docx' })).toBeInTheDocument();
    expect(screen.getByTitle('Editor: Plan.docx')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Close' })).toBeInTheDocument();
    await waitFor(() => expect(submit).toHaveBeenCalled());
    expect(document.title).toBe('Plan.docx – edit – Relay');
    submit.mockRestore();
  });

  it('says plainly when the attachment is not yours to edit', async () => {
    mocks.editSession.mockRejectedValue(new ApiError(403, 'Forbidden'));
    renderAt(3);
    expect(await screen.findByRole('heading', { level: 1, name: "You don't have access to the attachment" })).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Try again' })).not.toBeInTheDocument();
  });

  it('offers another try when the editor is down, with the server’s own words', async () => {
    mocks.editSession.mockRejectedValueOnce(new ApiError(503, 'The document editor is temporarily unavailable.'));
    renderAt(3);
    expect(await screen.findByText('The document editor is temporarily unavailable.')).toBeInTheDocument();

    mocks.editSession.mockResolvedValue({ actionUrl: 'https://office/edit', accessToken: 't', accessTokenTtl: 1, fileName: 'Plan.docx' });
    vi.spyOn(HTMLFormElement.prototype, 'submit').mockImplementation(() => {});
    fireEvent.click(screen.getByRole('button', { name: 'Try again' }));
    expect(await screen.findByRole('heading', { level: 1, name: 'Plan.docx' })).toBeInTheDocument();
    vi.restoreAllMocks();
  });

  describe('view mode (the eye)', () => {
    it('asks for a read-only session and opens Collabora with it', async () => {
      const submit = vi.spyOn(HTMLFormElement.prototype, 'submit').mockImplementation(() => {});
      mocks.editSession.mockResolvedValue({ kind: 'collabora', actionUrl: 'https://office/view', accessToken: 't', accessTokenTtl: 1, fileName: 'Plan.docx' });
      renderAt(3, 'view');

      expect(await screen.findByTitle('Editor: Plan.docx')).toBeInTheDocument();
      expect(mocks.editSession).toHaveBeenCalledWith(3, 'view');
      await waitFor(() => expect(submit).toHaveBeenCalled());
      expect(document.title).toBe('Plan.docx – view – Relay');
      submit.mockRestore();
    });

    it('shows a text file as text, never as a page, whatever type it was stored with', async () => {
      mocks.editSession.mockResolvedValue({ kind: 'native', actionUrl: null, accessToken: null, accessTokenTtl: null, fileName: 'notes.txt' });
      mocks.download.mockResolvedValue({ blob: new Blob(['<b>ahoj</b>'], { type: 'text/html' }), fileName: 'notes.txt' });
      renderAt(3, 'view');

      expect(await screen.findByText('<b>ahoj</b>')).toBeInTheDocument();
      expect(document.querySelector('iframe')).toBeNull();
    });

    it('frames a PDF from its same-origin URL, never a blob (Chrome blocks its viewer there)', async () => {
      URL.createObjectURL = vi.fn(() => 'blob:pdf');
      mocks.editSession.mockResolvedValue({ kind: 'native', actionUrl: null, accessToken: null, accessTokenTtl: null, fileName: 'Plan.PDF' });
      renderAt(3, 'view');

      expect(await screen.findByTitle('Preview: Plan.PDF')).toHaveAttribute('src', '/files/attachments/3');
      expect(mocks.download).not.toHaveBeenCalled();
      expect(URL.createObjectURL).not.toHaveBeenCalled();
    });

    it('explains a refusal in reading terms', async () => {
      mocks.editSession.mockRejectedValue(new ApiError(403, 'Forbidden'));
      renderAt(3, 'view');

      expect(await screen.findByText('Only people who see its task can view the attachment.')).toBeInTheDocument();
    });
  });
});
