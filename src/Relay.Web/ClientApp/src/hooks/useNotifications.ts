import { useInfiniteQuery, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { notificationsApi } from '../api/clients/notifications';
import type { NotificationItem } from '../api/contracts';
import { useUser } from '../auth/useUser';

export const notificationsQueryKey = ['notifications'] as const;
export const notificationHistoryQueryKey = ['notifications', 'history'] as const;


export function useNotifications() {
  const { data: user } = useUser();

  return useQuery({
    queryKey: notificationsQueryKey,
    queryFn: notificationsApi.list,
    enabled: !!user,
    staleTime: 30_000,
    refetchInterval: 60_000,
  });
}


export function useNotificationHistory() {
  const { data: user } = useUser();

  return useInfiniteQuery({
    queryKey: notificationHistoryQueryKey,
    queryFn: ({ pageParam }) => notificationsApi.history(pageParam ?? undefined),
    enabled: !!user,
    initialPageParam: undefined as { beforeCreatedAt: string; beforeId: number } | undefined,
    getNextPageParam: (lastPage) => {
      if (!lastPage.hasMore || lastPage.items.length === 0) return undefined;
      const last = lastPage.items[lastPage.items.length - 1];
      return { beforeCreatedAt: last.createdAt, beforeId: last.id };
    },
    staleTime: 30_000,
  });
}


export function useFlatNotificationHistory() {
  const query = useNotificationHistory();
  const items: NotificationItem[] = query.data?.pages.flatMap((p) => p.items) ?? [];
  return { ...query, items };
}


export function useMarkNotificationRead() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: (id: number) => notificationsApi.markRead(id),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: notificationsQueryKey });
      queryClient.invalidateQueries({ queryKey: notificationHistoryQueryKey });
    },
  });
}


export function useMarkAllNotificationsRead() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: () => notificationsApi.markAllRead(),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: notificationsQueryKey });
      queryClient.invalidateQueries({ queryKey: notificationHistoryQueryKey });
    },
  });
}
