import { http } from '../http';
import { ExportFormat } from '../contracts';
import type {
  AddAttachmentMetadata,
  AddAttachmentResponse,
  AdminAttachmentFilters,
  AdminAttachmentPage,
  AttachmentStorageAudit,
  AttachmentEditSession,
  GetAttachmentsResponse,
} from '../contracts';

const base = '/api/v1/attachments';

export const attachmentsApi = {
  forAssignment: (assignmentId: number) =>
    http.get<GetAttachmentsResponse>(`${base}?assignmentId=${assignmentId}`),

  editSession: (id: number, mode: 'edit' | 'view' = 'edit') =>
    http.get<AttachmentEditSession>(`${base}/${id}/edit-session${mode === 'view' ? '?mode=view' : ''}`),

  upload: (file: File, metadata: AddAttachmentMetadata) => {
    const form = new FormData();
    form.append('file', file);
    form.append('metadata', JSON.stringify(metadata));
    return http.postForm<AddAttachmentResponse>(base, form);
  },

  download: (id: number) => http.download(`${base}/${id}/download`),

  /** Admin → Attachments: one page of the department's (or, for a super-admin, every department's) attachments. */
  adminList: (filters: AdminAttachmentFilters) => http.post<AdminAttachmentPage>(`${base}/paged`, filters),

  /** The same filters as a file, without paging. */
  adminExport: (filters: AdminAttachmentFilters, format: ExportFormat) =>
    http.downloadPost(`${base}/paged/export?format=${format}`, filters),

  /** Super-admin only; a 409 carries the reason in its message. */
  restore: (id: number) => http.post<void>(`${base}/${id}/restore`),

  storageAudit: () => http.get<AttachmentStorageAudit>(`${base}/storage-audit`),

  remove: (id: number) => http.delete<void>(`${base}/${id}`),
};
