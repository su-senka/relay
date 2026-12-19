import { http } from '../http';
import type { NotificationSettingsResponse } from '../contracts';

const base = '/api/v1/notification-settings';

export const notificationSettingsApi = {
  get: (assignmentId: number) => http.get<NotificationSettingsResponse>(`${base}/${assignmentId}`),

  upsert: (assignmentId: number, settings: number) =>
    http.put<NotificationSettingsResponse>(`${base}/${assignmentId}`, { settings }),
};
