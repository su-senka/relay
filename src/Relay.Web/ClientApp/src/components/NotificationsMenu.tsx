import { useRef, useState } from 'react';
import NotificationsNoneRoundedIcon from '@mui/icons-material/NotificationsNoneRounded';
import { Box, Button, Divider, IconButton, Popover, Tooltip, Typography } from '@mui/material';
import { useNavigate } from 'react-router';
import { useMarkNotificationRead, useNotifications } from '../hooks/useNotifications';
import { NotificationBadge } from './NotificationBadge';
import { NotificationRow } from './NotificationRow';
import { ScrollFeed } from './ScrollFeed';

/**
 * The rows the bell shows. The unread list holds up to 100, and each row is a dozen elements: all
 * of them made the popover the heaviest thing on the page. The rest are on the profile.
 */
const MENU_ROWS = 20;

export function NotificationsMenu() {
  const anchorRef = useRef<HTMLButtonElement>(null);
  const [open, setOpen] = useState(false);
  const navigate = useNavigate();

  const { data } = useNotifications();
  const markReadMutation = useMarkNotificationRead();

  const items = data?.items ?? [];

  return (
    <>
      <Tooltip title="Notifications">
        <IconButton
          ref={anchorRef}
          size="small"
          aria-label={items.length > 0 ? `Notifications, ${items.length} unread` : 'Notifications'}
          aria-haspopup="dialog"
          aria-expanded={open}
          onClick={() => setOpen(true)}
          sx={{ color: 'text.secondary' }}
        >
          <NotificationBadge count={items.length}>
            <NotificationsNoneRoundedIcon />
          </NotificationBadge>
        </IconButton>
      </Tooltip>

      <Popover
        open={open}
        anchorEl={anchorRef.current}
        onClose={() => setOpen(false)}
        anchorOrigin={{ vertical: 'bottom', horizontal: 'right' }}
        transformOrigin={{ vertical: 'top', horizontal: 'right' }}
      >
        <Box sx={{ width: 380, maxWidth: '90vw' }} role="dialog" aria-label="Notifications">
          <Typography variant="subtitle2" component="h2" sx={{ px: 2, py: 1.5 }}>
            Notifications
          </Typography>
          <Divider />
          {items.length === 0 ? (
            <Box sx={{ py: 4, textAlign: 'center', color: 'text.secondary' }}>
              <Typography variant="body2">No notifications</Typography>
            </Box>
          ) : (
            <ScrollFeed label="Unread notifications" maxHeight="min(26rem, 70dvh)">
              {items.slice(0, MENU_ROWS).map((item, index) => (
                <Box component="li" key={item.id}>
                  {index > 0 && <Divider sx={{ ml: 2.5 }} />}
                  <NotificationRow
                    item={item}
                    onMarkRead={markReadMutation.mutate}
                    markReadPending={markReadMutation.isPending}
                    onNavigate={() => setOpen(false)}
                  />
                </Box>
              ))}
              {items.length > MENU_ROWS && (
                <Box component="li">
                  <Typography
                    variant="caption"
                    component="div"
                    sx={{
                      color: 'text.secondary',
                      px: 2.5,
                      py: 1.25
                    }}>
                    {`${items.length} unread, the newest ${MENU_ROWS} here.`}
                  </Typography>
                </Box>
              )}
            </ScrollFeed>
          )}
          <Divider />
          <Box sx={{ textAlign: 'center', py: 0.5 }}>
            <Button
              size="small"
              color="inherit"
              onClick={() => {
                setOpen(false);
                navigate('/profile#notifications');
              }}
            >
              Show all
            </Button>
          </Box>
        </Box>
      </Popover>
    </>
  );
}
