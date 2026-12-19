import { http } from '../http';
import type { AddCommentRequest, AddCommentResponse, GetCommentsResponse } from '../contracts';

const base = '/api/v1/comments';

export const commentsApi = {
  forAssignment: (assignmentId: number) =>
    http.get<GetCommentsResponse>(`${base}?assignmentId=${assignmentId}`),

  
  add: (request: AddCommentRequest, idempotencyKey: string) =>
    http.post<AddCommentResponse>(base, request, { 'X-Idempotency-Key': idempotencyKey }),

  remove: (id: number, authorGuid: string) =>
    http.delete<void>(`${base}/${id}?authorGuid=${encodeURIComponent(authorGuid)}`),
};
