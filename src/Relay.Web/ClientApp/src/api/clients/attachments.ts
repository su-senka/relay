import { http } from '../http';
import type {
  AddAttachmentMetadata,
  AddAttachmentResponse,
  AttachmentEditSession,
  GetAttachmentsResponse,
} from '../contracts';

const base = '/api/v1/attachments';

export const attachmentsApi = {
  forAssignment: (assignmentId: number) =>
    http.get<GetAttachmentsResponse>(`${base}?assignmentId=${assignmentId}`),

  editSession: (id: number) => http.get<AttachmentEditSession>(`${base}/${id}/edit-session`),

  upload: (file: File, metadata: AddAttachmentMetadata) => {
    const form = new FormData();
    form.append('file', file);
    form.append('metadata', JSON.stringify(metadata));
    return http.postForm<AddAttachmentResponse>(base, form);
  },

  download: (id: number) => http.download(`${base}/${id}/download`),

  remove: (id: number) => http.delete<void>(`${base}/${id}`),
};
