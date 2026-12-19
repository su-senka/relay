import { http } from '../http';
import type { ListNotificationHistoryResponse, ListNotificationsResponse } from '../contracts';

const base = '/api/v1/notifications';


export interface NotificationHistoryCursor {
  beforeCreatedAt: string;
  beforeId: number;
}

export const notificationsApi = {
  
  list: () => http.get<ListNotificationsResponse>(base),

  
  history: (cursor?: NotificationHistoryCursor, take = 20) => {
    const params = new URLSearchParams({ take: String(take) });
    if (cursor) {
      params.set('beforeCreatedAt', cursor.beforeCreatedAt);
      params.set('beforeId', String(cursor.beforeId));
    }
    return http.get<ListNotificationHistoryResponse>(`${base}/history?${params.toString()}`);
  },

  markRead: (id: number) => http.put<void>(`${base}/${id}/read`),

  markAllRead: () => http.put<void>(`${base}/read-all`),
};
