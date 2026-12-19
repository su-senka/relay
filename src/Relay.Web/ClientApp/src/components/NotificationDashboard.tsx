import DoneAllIcon from '@mui/icons-material/DoneAll';
import DoneIcon from '@mui/icons-material/Done';
import NotificationsIcon from '@mui/icons-material/Notifications';
import {
  Avatar,
  Badge,
  Box,
  Button,
  Chip,
  Divider,
  IconButton,
  Paper,
  Stack,
  Tooltip,
  Typography,
} from '@mui/material';
import { useNavigate } from 'react-router';
import type { NotificationItem } from '../api/contracts';
import {
  useFlatNotificationHistory,
  useMarkAllNotificationsRead,
  useMarkNotificationRead,
  useNotifications,
} from '../hooks/useNotifications';
import { EmptyState } from './EmptyState';
import { QueryStateGate } from './QueryStateGate';
import { formatDateTime, formatRelativeTime } from '../lib/format';
import { notificationKind } from '../lib/notificationLabels';


function NotificationRow({
  item,
  onMarkRead,
  markReadPending,
}: {
  item: NotificationItem;
  onMarkRead: (id: number) => void;
  markReadPending: boolean;
}) {
  const navigate = useNavigate();
  const meta = notificationKind(item.type);
  const unread = !item.isRead;

  const handleOpen = () => {
    if (unread) onMarkRead(item.id);
    if (item.assignmentId != null) navigate(`/assignments/${item.assignmentId}`);
  };

  return (
    <Stack
      direction="row"
      spacing={1.5}
      alignItems="flex-start"
      onClick={handleOpen}
      sx={{
        px: 2,
        py: 1.25,
        cursor: item.assignmentId != null || unread ? 'pointer' : 'default',
        borderLeft: 3,
        borderColor: unread ? 'error.main' : 'transparent',
        bgcolor: unread ? 'action.hover' : 'transparent',
        transition: 'background-color 120ms',
        '&:hover': { bgcolor: 'action.selected' },
      }}
    >
      <Avatar
        variant="rounded"
        sx={{
          width: 34,
          height: 34,
          bgcolor: (t) => t.palette[meta.color].main,
          color: (t) => t.palette[meta.color].contrastText,
        }}
      >
        <meta.Icon fontSize="small" />
      </Avatar>

      <Box sx={{ minWidth: 0, flexGrow: 1 }}>
        <Stack direction="row" spacing={1} alignItems="center" flexWrap="wrap" useFlexGap>
          <Chip
            label={meta.label}
            size="small"
            color={meta.color}
            variant="outlined"
            sx={{ height: 20, fontSize: '0.68rem' }}
          />
          {unread && (
            <Box
              component="span"
              sx={{ width: 8, height: 8, borderRadius: '50%', bgcolor: 'error.main', flexShrink: 0 }}
            />
          )}
        </Stack>
        <Typography
          variant="body2"
          sx={{ mt: 0.5, fontWeight: unread ? 600 : 400, color: unread ? 'text.primary' : 'text.secondary' }}
        >
          {item.message}
        </Typography>
        <Tooltip title={formatDateTime(item.createdAt)}>
          <Typography variant="caption" color="text.secondary" sx={{ cursor: 'default' }}>
            {formatRelativeTime(item.createdAt)}
          </Typography>
        </Tooltip>
      </Box>

      {unread && (
        <Tooltip title="Označit jako přečtené">
          <span>
            <IconButton
              size="small"
              aria-label="Označit jako přečtené"
              disabled={markReadPending}
              onClick={(e) => {
                e.stopPropagation();
                onMarkRead(item.id);
              }}
            >
              <DoneIcon fontSize="small" />
            </IconButton>
          </span>
        </Tooltip>
      )}
    </Stack>
  );
}


export function NotificationDashboard() {
  const unread = useNotifications();
  const history = useFlatNotificationHistory();
  const markRead = useMarkNotificationRead();
  const markAllRead = useMarkAllNotificationsRead();

  const unreadCount = unread.data?.items.length ?? 0;

  return (
    <Paper variant="outlined" sx={{ height: '100%', display: 'flex', flexDirection: 'column' }}>
      <Stack
        direction="row"
        alignItems="center"
        spacing={1}
        sx={{ px: 2.5, py: 1.75 }}
      >
        <Badge badgeContent={unreadCount} color="error">
          <NotificationsIcon color="action" />
        </Badge>
        <Typography variant="h6" sx={{ flexGrow: 1 }}>
          Oznámení
        </Typography>
        <Button
          size="small"
          startIcon={<DoneAllIcon />}
          disabled={unreadCount === 0 || markAllRead.isPending}
          onClick={() => markAllRead.mutate()}
        >
          Označit vše jako přečtené
        </Button>
      </Stack>
      <Divider />

      <Box sx={{ maxHeight: 460, overflowY: 'auto', flexGrow: 1 }}>
        <QueryStateGate isPending={history.isPending} error={history.error}>
          {history.items.length === 0 ? (
            <EmptyState message="Nemáte žádná oznámení." />
          ) : (
            <>
              {history.items.map((item, index) => (
                <Box key={item.id}>
                  {index > 0 && <Divider />}
                  <NotificationRow
                    item={item}
                    onMarkRead={markRead.mutate}
                    markReadPending={markRead.isPending}
                  />
                </Box>
              ))}

              {history.hasNextPage && (
                <>
                  <Divider />
                  <Box sx={{ textAlign: 'center', py: 1.5 }}>
                    <Button
                      size="small"
                      onClick={() => history.fetchNextPage()}
                      disabled={history.isFetchingNextPage}
                    >
                      {history.isFetchingNextPage ? 'Načítání…' : 'Načíst starší oznámení'}
                    </Button>
                  </Box>
                </>
              )}
            </>
          )}
        </QueryStateGate>
      </Box>
    </Paper>
  );
}
