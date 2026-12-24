import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { ThemeProvider } from '@mui/material';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { MemoryRouter } from 'react-router';
import { buildTheme } from '../../theme';
import type { AdminAttachmentRow } from '../../api/contracts';
import { AttachmentsPanel } from './AttachmentsPanel';

const mocks = vi.hoisted(() => ({
  adminList: vi.fn(),
  restore: vi.fn(),
  remove: vi.fn(),
  sections: vi.fn(),
  departments: vi.fn(),
}));

vi.mock('../../api/clients/attachments', () => ({
  attachmentsApi: {
    adminList: mocks.adminList,
    restore: mocks.restore,
    remove: mocks.remove,
    download: vi.fn(),
    adminExport: vi.fn(),
    storageAudit: vi.fn(),
  },
}));
vi.mock('../../api/clients/lookups', () => ({ sectionsLookupApi: { forDepartment: mocks.sections } }));
vi.mock('../../api/clients/departments', () => ({ departmentsApi: { all: mocks.departments } }));
vi.mock('../../context/year', () => ({ useSelectedYear: () => ({ year: 2026 }) }));
vi.mock('../../components/SinglePersonPicker', () => ({ SinglePersonPicker: () => null }));

const notify = Object.assign(vi.fn(), { error: vi.fn() });

const row = (over: Partial<AdminAttachmentRow>): AdminAttachmentRow => ({
  id: 1,
  assignmentId: 10,
  assignmentCode: '1/2026',
  assignmentName: 'Task',
  assignmentIsLocked: false,
  primaryDepartmentId: 5,
  primaryDepartmentCode: 101,
  isSharedIn: false,
  fileName: 'plan.docx',
  contentType: 'application/octet-stream',
  sizeBytes: 2048,
  author: { guid: 'g', displayName: 'Sam' } as AdminAttachmentRow['author'],
  dateInserted: '2026-03-01T10:00:00Z',
  dateModified: null,
  isHidden: false,
  canDelete: true,
  canRestore: false,
  ...over,
});

function renderIn(node: React.ReactNode) {
  render(
    <MemoryRouter>
      <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
        <ThemeProvider theme={buildTheme('light')}>{node}</ThemeProvider>
      </QueryClientProvider>
    </MemoryRouter>,
  );
}

beforeEach(() => {
  notify.mockReset();
  notify.error.mockReset();
  mocks.sections.mockReset().mockResolvedValue([]);
  mocks.departments.mockReset().mockResolvedValue([]);
  mocks.restore.mockReset().mockResolvedValue(undefined);
  mocks.adminList.mockReset().mockResolvedValue({
    items: [row({}), row({ id: 2, fileName: 'old.pdf', isHidden: true, canDelete: false, canRestore: true })],
    total: 2,
  });
});

describe('AttachmentsPanel', () => {
  it('marks a deleted file and offers no download for it', async () => {
    renderIn(<AttachmentsPanel mode="app" notify={notify} />);

    expect(await screen.findByText('old.pdf')).toBeTruthy();
    // The row's mark, not the "Deleted" segment of the state filter.
    expect(screen.getByText('Deleted', { selector: 'span.MuiTypography-caption' })).toBeTruthy();

    fireEvent.click(screen.getByRole('button', { name: 'Actions for old.pdf' }));
    expect(screen.queryByRole('menuitem', { name: 'Download' })).toBeNull();
    expect(screen.getByRole('menuitem', { name: 'Restore' })).toBeTruthy();
  });

  it('a department admin gets no restore, and the list is asked for the department', async () => {
    mocks.adminList.mockResolvedValue({ items: [row({})], total: 1 });
    renderIn(<AttachmentsPanel mode="department" departmentId={5} notify={notify} />);

    await screen.findByText('plan.docx');
    fireEvent.click(screen.getByRole('button', { name: 'Actions for plan.docx' }));
    expect(screen.queryByRole('menuitem', { name: 'Restore' })).toBeNull();
    expect(screen.getByRole('menuitem', { name: 'Delete' })).toBeTruthy();
    expect(mocks.adminList.mock.calls[0][0]).toMatchObject({ departmentId: 5, year: 2026, state: 'Active' });
  });

  it('restores a deleted file and says so', async () => {
    renderIn(<AttachmentsPanel mode="app" notify={notify} />);
    await screen.findByText('old.pdf');

    fireEvent.click(screen.getByRole('button', { name: 'Actions for old.pdf' }));
    fireEvent.click(screen.getByRole('menuitem', { name: 'Restore' }));

    await waitFor(() => expect(mocks.restore).toHaveBeenCalledWith(2));
    await waitFor(() => expect(notify).toHaveBeenCalledWith('Attachment restored.'));
  });
});
