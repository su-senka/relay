import { http } from '../http';

export type EmailMode = 'Off' | 'AllowList' | 'On';

export interface EmailSettings {
  mode: EmailMode;
  allowListCount: number;
  allowList: string[];
}

const base = '/api/v1/email-settings';

export const emailSettingsApi = {
  get: () => http.get<EmailSettings>(base),

  setMode: (mode: EmailMode) => http.put<EmailSettings>(`${base}/mode`, { mode }),

  uploadAllowList: (file: File) => {
    const form = new FormData();
    form.append('file', file);
    return http.postForm<EmailSettings>(`${base}/allow-list`, form);
  },
};
