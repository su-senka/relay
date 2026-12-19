import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { ThemeProvider } from '@mui/material';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { buildTheme } from '../theme';
import { ApiError } from '../api/http';
import { AttachmentsSection } from './AttachmentsSection';

const mocks = vi.hoisted(() => ({ forAssignment: vi.fn(), upload: vi.fn(), toast: Object.assign(vi.fn(), { error: vi.fn() }) }));
vi.mock('../api/clients/attachments', () => ({
  attachmentsApi: { forAssignment: mocks.forAssignment, upload: mocks.upload, download: vi.fn(), remove: vi.fn() },
}));
vi.mock('../context/toast', () => ({ useToast: () => mocks.toast }));
vi.mock('../auth/useUser', () => ({ useUser: () => ({ data: { id: 'me', name: 'Me' } }) }));

function renderSection(canWrite = true, failedUploads?: string[]) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: false } } });
  return render(
    <QueryClientProvider client={client}>
      <ThemeProvider theme={buildTheme('light')}>
        <AttachmentsSection assignmentId={5} year={2026} departmentCode={7} canWrite={canWrite} failedUploads={failedUploads} />
      </ThemeProvider>
    </QueryClientProvider>,
  );
}

const files = (n: number) => Array.from({ length: n }, (_, i) => new File(['x'], `f${i}.txt`));

describe('AttachmentsSection', () => {
  beforeEach(() => {
    mocks.forAssignment.mockReset().mockResolvedValue({ attachments: [] });
    mocks.upload.mockReset().mockResolvedValue({});
  });

  it.each([
    [3, 'Uploaded 3 files.'],
    [5, 'Uploaded 5 files.'],
  ])('reports %i uploaded files with the plural', async (count, message) => {
    const { container } = renderSection();
    expect(await screen.findByRole('heading', { name: 'Attachments' })).toBeInTheDocument();

    fireEvent.change(container.querySelector('input[type="file"]')!, { target: { files: files(count) } });

    expect(await screen.findByText(message)).toBeInTheDocument();
  });

  it('is not there at all for someone who may not read the attachments', async () => {
    mocks.forAssignment.mockRejectedValue(new ApiError(403, 'Forbidden'));
    const { container } = renderSection();

    await waitFor(() => expect(mocks.forAssignment).toHaveBeenCalled());
    await waitFor(() => expect(container).toBeEmptyDOMElement());
    expect(screen.queryByText("Couldn't load the data. Please try again.")).not.toBeInTheDocument();
  });

  it('lets a reader download but not upload or delete', async () => {
    mocks.forAssignment.mockResolvedValue({
      attachments: [{ id: 1, safeFileName: 'plan.pdf', authorCommonName: 'Sam', dateInserted: '2026-10-01T10:00:00Z', isHidden: false }],
    });
    renderSection(false);

    expect(await screen.findByText('plan.pdf')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Download' })).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /Upload/ })).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Delete attachment' })).not.toBeInTheDocument();
  });

  it.each([
    [true, 1],
    [false, 0],
  ])('shows the online-edit pencil only to a writer (canWrite=%s)', async (canWrite, pencils) => {
    mocks.forAssignment.mockResolvedValue({
      attachments: [{ id: 1, safeFileName: 'plan.docx', authorCommonName: 'Sam', dateInserted: '2026-10-01T10:00:00Z', isHidden: false }],
    });
    renderSection(canWrite);

    expect(await screen.findByText('plan.docx')).toBeInTheDocument();
    expect(screen.queryAllByRole('button', { name: 'Edit online' })).toHaveLength(pencils);
  });

  it.each([
    [true, ['View', 'Copy read-only link', 'Edit online', 'Download', 'Delete attachment']],
    [false, ['View', 'Copy read-only link', 'Download']],
  ])('icon set for canWrite=%s: eye · link · pencil · download · delete', async (canWrite, icons) => {
    mocks.forAssignment.mockResolvedValue({
      attachments: [{ id: 1, safeFileName: 'plan.docx', authorCommonName: 'Sam', dateInserted: '2026-10-01T10:00:00Z', isHidden: false, viewMode: 'collabora' }],
    });
    renderSection(canWrite);

    expect(await screen.findByText('plan.docx')).toBeInTheDocument();
    const names = screen.getAllByRole('button').map((b) => b.getAttribute('aria-label')).filter(Boolean);
    expect(names).toEqual(icons);
  });

  it('has no eye for a type the web cannot show', async () => {
    mocks.forAssignment.mockResolvedValue({
      attachments: [{ id: 1, safeFileName: 'data.zip', authorCommonName: 'Sam', dateInserted: '2026-10-01T10:00:00Z', isHidden: false, viewMode: null }],
    });
    renderSection();

    expect(await screen.findByText('data.zip')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'View' })).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Copy read-only link' })).not.toBeInTheDocument();
  });

  // The link is the in-app viewer, which signs a person in and checks the task's read right.
  it('copies the read-only viewer link and says so', async () => {
    const writeText = vi.fn().mockResolvedValue(undefined);
    Object.assign(navigator, { clipboard: { writeText } });
    mocks.forAssignment.mockResolvedValue({
      attachments: [{ id: 42, safeFileName: 'plan.pdf', authorCommonName: 'Sam', dateInserted: '2026-10-01T10:00:00Z', isHidden: false, viewMode: 'native' }],
    });
    renderSection(false);

    fireEvent.click(await screen.findByRole('button', { name: 'Copy read-only link' }));

    await waitFor(() => expect(writeText).toHaveBeenCalledWith(`${window.location.origin}/attachments/42/view`));
    expect(mocks.toast).toHaveBeenCalledWith('Link copied.');
  });

  it('refuses an empty file without sending it', async () => {
    const { container } = renderSection();
    expect(await screen.findByRole('heading', { name: 'Attachments' })).toBeInTheDocument();

    fireEvent.change(container.querySelector('input[type="file"]')!, { target: { files: [new File([], 'empty.txt')] } });

    expect(await screen.findByText(/empty\.txt \(The file is empty \(0 B\) and can't be uploaded\.\)/)).toBeInTheDocument();
    expect(mocks.upload).not.toHaveBeenCalled();
  });

  it('names the files the create form could not upload, so they get added again', async () => {
    renderSection(true, ['b.docx (An attachment with the same name already exists.)']);

    expect(await screen.findByRole('alert')).toHaveTextContent(
      "The task was created, but this attachment didn't upload: b.docx (An attachment with the same name already exists.). Please add it again.",
    );
  });

  it('turns down a file over the API limit without sending it', async () => {
    const { container } = renderSection();
    await screen.findByRole('heading', { name: 'Attachments' });
    const big = new File(['x'], 'big.zip');
    Object.defineProperty(big, 'size', { value: 50 * 1024 * 1024 + 1 });

    fireEvent.change(container.querySelector('input[type="file"]')!, { target: { files: [big] } });

    expect(await screen.findByText(/big\.zip \(The attachment is over the 50 MB limit\.\)/)).toBeInTheDocument();
    expect(mocks.upload).not.toHaveBeenCalled();
  });
});
