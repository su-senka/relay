import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { ThemeProvider } from '@mui/material';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { MemoryRouter } from 'react-router';
import { ApiError } from '../../api/http';
import { buildTheme } from '../../theme';
import { ManualPanel } from './ManualPanel';

const mocks = vi.hoisted(() => ({ info: vi.fn(), upload: vi.fn(), remove: vi.fn() }));

vi.mock('../../api/clients/manual', async (importOriginal) => ({
  ...(await importOriginal<typeof import('../../api/clients/manual')>()),
  manualApi: { info: mocks.info, upload: mocks.upload, remove: mocks.remove },
}));

const notify = Object.assign(vi.fn(), { error: vi.fn() });
const none = { exists: false, sizeBytes: null, uploadedUtc: null };
const one = { exists: true, sizeBytes: 2 * 1024 * 1024, uploadedUtc: '2026-12-02T10:00:00Z' };

function renderPanel() {
  render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      <ThemeProvider theme={buildTheme('light')}>
        <MemoryRouter>
          <ManualPanel notify={notify} />
        </MemoryRouter>
      </ThemeProvider>
    </QueryClientProvider>,
  );
}

function pick(file: File) {
  fireEvent.change(screen.getByLabelText('Manual PDF file'), { target: { files: [file] } });
}

const pdf = () => new File(['%PDF-1.7'], 'Manual.pdf', { type: 'application/pdf' });

beforeEach(() => {
  notify.mockReset();
  notify.error.mockReset();
  mocks.info.mockReset();
  mocks.upload.mockReset();
  mocks.remove.mockReset();
});

describe('ManualPanel', () => {
  it('says there is none, and uploads a PDF', async () => {
    mocks.info.mockResolvedValue(none);
    mocks.upload.mockResolvedValue(one);
    renderPanel();

    expect(await screen.findByText(/No manual is uploaded/)).toBeInTheDocument();
    pick(pdf());

    await waitFor(() => expect(notify).toHaveBeenCalledWith('Manual uploaded.'));
    expect(mocks.upload.mock.calls[0][0]).toBeInstanceOf(File);
    expect(await screen.findByRole('button', { name: 'Replace PDF' })).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'View' })).toHaveAttribute('href', '/manual');
  });

  it('refuses a file that is not a PDF without uploading it', async () => {
    mocks.info.mockResolvedValue(none);
    renderPanel();

    await screen.findByText(/No manual is uploaded/);
    pick(new File(['x'], 'navod.docx', { type: 'application/vnd.openxmlformats-officedocument.wordprocessingml.document' }));

    expect(await screen.findByText(/isn't a PDF/)).toBeInTheDocument();
    expect(mocks.upload).not.toHaveBeenCalled();
  });

  it('shows the server refusal and keeps the old manual', async () => {
    mocks.info.mockResolvedValue(one);
    mocks.upload.mockRejectedValue(new ApiError(400, "The file isn't a PDF. The manual is uploaded as a PDF."));
    renderPanel();

    await screen.findByRole('button', { name: 'Replace PDF' });
    pick(pdf());

    expect(await screen.findByText(/The manual is unchanged/)).toBeInTheDocument();
  });

  it('deletes only after the confirmation', async () => {
    mocks.info.mockResolvedValue(one);
    mocks.remove.mockResolvedValue(none);
    renderPanel();

    fireEvent.click(await screen.findByRole('button', { name: 'Delete' }));
    expect(mocks.remove).not.toHaveBeenCalled();
    fireEvent.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Delete' }));

    await waitFor(() => expect(notify).toHaveBeenCalledWith('Manual deleted.'));
    expect(await screen.findByText(/No manual is uploaded/)).toBeInTheDocument();
  });
});
