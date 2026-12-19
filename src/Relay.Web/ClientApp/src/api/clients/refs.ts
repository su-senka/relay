import { http } from '../http';
import type { ResolveRefsResponse } from '../contracts';

/** References in rich text. */
export const refsApi = {
  /** Everything one text's chips show, in one call. */
  resolve: (request: { assignmentIds: number[] }) => http.post<ResolveRefsResponse>('/api/v1/refs/resolve', request),
};
