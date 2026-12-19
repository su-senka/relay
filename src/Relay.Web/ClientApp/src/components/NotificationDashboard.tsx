import { useEffect, useRef } from 'react';
import { Box, Button, Divider } from '@mui/material';
import {
  useFlatNotificationHistory,
  useMarkAllNotificationsRead,
  useMarkNotificationRead,
  useNotifications,
} from '../hooks/useNotifications';
import { useViewportFill } from '../hooks/useViewportFill';
import { EmptyState } from './EmptyState';
import { NotificationRow } from './NotificationRow';
import { QueryStateGate } from './QueryStateGate';
import { ScrollFeed } from './ScrollFeed';
import { Surface } from './Surface';

/**
 * The notification history, newest first, unread marked. The card is at most as tall as the
 * window: it ends where the window ends (on a phone, a screen minus the bar), and the rows scroll
 * inside it as a feed. Older ones load as the end of the feed comes into view, or by the button
 * there.
 */
export function NotificationDashboard() {
  const unread = useNotifications();
  const history = useFlatNotificationHistory();
  const markRead = useMarkNotificationRead();
  const markAllRead = useMarkAllNotificationsRead();
  const fill = useViewportFill<HTMLDivElement>(true, { minRem: 24 });
  const moreRef = useRef<HTMLLIElement>(null);

  const unreadCount = unread.data?.items.length ?? 0;
  const { hasNextPage, isFetchingNextPage, fetchNextPage } = history;

  // The end of the feed in view: load the next page. The button stays for keyboards and for a
  // browser without IntersectionObserver.
  useEffect(() => {
    const more = moreRef.current;
    if (!more || !hasNextPage || typeof IntersectionObserver === 'undefined') return;
    const observer = new IntersectionObserver(
      ([entry]) => {
        if (entry.isIntersecting && !isFetchingNextPage) void fetchNextPage();
      },
      { root: more.parentElement, rootMargin: '0px 0px 120px 0px' },
    );
    observer.observe(more);
    return () => observer.disconnect();
  }, [hasNextPage, isFetchingNextPage, fetchNextPage]);

  return (
    <Box ref={fill.ref} sx={{ minWidth: 0 }}>
      <Surface
        title="Notifications"
        subtitle={unreadCount > 0 ? `${unreadCount} unread` : 'All read'}
        action={
          unreadCount > 0 && (
            <Button size="small" color="inherit" disabled={markAllRead.isPending} onClick={() => markAllRead.mutate()}>
              Mark all as read
            </Button>
          )
        }
        flush
        scroll
        // The app bar is 56px; the rest of the window, less a gutter, is the most the card takes.
        sx={{ maxHeight: fill.room !== null ? `${fill.room}px` : 'calc(100dvh - 56px - 2rem)' }}
      >
        <QueryStateGate isPending={history.isPending} error={history.error}>
          {history.items.length === 0 ? (
            <Box sx={{ px: 2.5, pb: 1.5 }}>
              <EmptyState compact message="You have no notifications." />
            </Box>
          ) : (
            <ScrollFeed label="Notifications" fill sx={{ pb: 1 }}>
              {history.items.map((item, index) => (
                <Box component="li" key={item.id}>
                  {index > 0 && <Divider sx={{ ml: 2.5 }} />}
                  <NotificationRow item={item} onMarkRead={markRead.mutate} markReadPending={markRead.isPending} />
                </Box>
              ))}
              {hasNextPage && (
                <Box component="li" ref={moreRef} sx={{ textAlign: 'center', pt: 1 }}>
                  <Button size="small" color="inherit" onClick={() => fetchNextPage()} disabled={isFetchingNextPage}>
                    {isFetchingNextPage ? 'Loading…' : 'Load older notifications'}
                  </Button>
                </Box>
              )}
            </ScrollFeed>
          )}
        </QueryStateGate>
      </Surface>
    </Box>
  );
}
