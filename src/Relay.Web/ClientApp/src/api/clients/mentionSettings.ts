import { http } from '../http';
import type { MentionPreferences } from '../contracts';

/** The super-admin's app-wide "Mention notifications". */
export const notificationSwitchesApi = {
  get: () => http.get<{ mentionNotices: boolean }>('/api/v1/notification-switches'),
  set: (mentionNotices: boolean) => http.put<{ mentionNotices: boolean }>('/api/v1/notification-switches', { mentionNotices }),
};

/** The signed-in user's own switch in Profile. */
export const mentionPreferencesApi = {
  get: () => http.get<MentionPreferences>('/api/v1/profile/notifications'),
  set: (mentionNotices: boolean) => http.put<MentionPreferences>('/api/v1/profile/notifications', { mentionNotices }),
};
