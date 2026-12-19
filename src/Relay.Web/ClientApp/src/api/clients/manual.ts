import { http } from '../http';

/** The user manual (Manual): one PDF a super-admin uploads in Admin → Manual. */
export interface ManualInfo {
  exists: boolean;
  sizeBytes: number | null;
  uploadedUtc: string | null;
}

const base = '/api/v1/manual';

/**
 * The PDF for the page's frame and the download link: a Relay.Web route that forwards to `GET /api/v1/manual`.
 * Outside /api, so a plain browser request (no X-CSRF header) loads it.
 */
export const manualPdfUrl = '/manual.pdf';

export const manualQueryKey = ['manual'] as const;

/** The largest PDF the server takes (IManualStore.MaxBytes). */
export const MANUAL_MAX_BYTES = 50 * 1024 * 1024;

export const manualApi = {
  info: () => http.get<ManualInfo>(`${base}/info`),

  upload: (file: File) => {
    const form = new FormData();
    form.append('file', file);
    return http.postForm<ManualInfo>(base, form);
  },

  remove: () => http.delete<ManualInfo>(base),
};
