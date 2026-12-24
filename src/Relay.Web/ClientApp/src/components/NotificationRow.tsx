import type { ReactNode } from 'react';
import DoneIcon from '@mui/icons-material/Done';
import { Box, ButtonBase, IconButton, Stack, Tooltip, Typography } from '@mui/material';
import { Link } from 'react-router';
import type { NotificationItem } from '../api/contracts';
import { formatDateTime, formatRelativeTime } from '../lib/format';
import { notificationKind, notificationText } from '../lib/notificationLabels';
import { visuallyHidden } from '../lib/a11y';

const rowSx = {
  flexGrow: 1,
  minWidth: 0,
  px: 2.5,
  py: 1.25,
  gap: 1,
  justifyContent: 'flex-start',
  alignItems: 'flex-start',
  textAlign: 'left',
  borderRadius: 0,
  transition: (t: { app: { easing: string } }) => `background-color .14s ${t.app.easing}`,
  '&:hover': { bgcolor: 'action.hover' },
} as const;

/**
 * One notification: what happened, the task's name, its number and when. A row that leads
 * somewhere is a link (and marks itself read on the way); an unread row with nowhere to go is a
 * button that marks it read; a read one is plain text. "Mark as read" sits beside the
 * row, never inside it. `onNavigate` lets the bell's popover close as the link is followed.
 */
export function NotificationRow({
  item,
  onMarkRead,
  markReadPending,
  onNavigate,
}: {
  item: NotificationItem;
  onMarkRead: (id: number) => void;
  markReadPending: boolean;
  onNavigate?: () => void;
}) {
  const meta = notificationKind(item.type);
  const text = notificationText(item);
  const unread = !item.isRead;

  const body: ReactNode = (
    <>
      {/* Unread marker in its own gutter, in the accent: the Mail convention. */}
      <Box sx={{ width: 10, pt: 0.75, flexShrink: 0 }}>
        {unread && <Box sx={{ width: 8, height: 8, borderRadius: '50%', bgcolor: 'primary.main' }} />}
      </Box>
      <Box
        sx={{
          pt: 0.25,
          flexShrink: 0,
          display: 'flex',
          color: (t) => (meta.tone === 'neutral' ? t.palette.text.secondary : t.app.data[meta.tone]),
        }}
      >
        <meta.Icon fontSize="small" />
      </Box>
      <Box sx={{ minWidth: 0, flexGrow: 1 }}>
        <Typography variant="body2" component="span" sx={{ display: 'block', fontWeight: 600 }}>
          {text.what}
          {unread && <Box component="span" sx={visuallyHidden}>, unread</Box>}
        </Typography>
        {text.task && (
          <Typography
            variant="body2"
            component="span"
            sx={{ display: 'block', mt: 0.25, overflowWrap: 'anywhere', color: unread ? 'text.primary' : 'text.secondary' }}
          >
            {text.task}
          </Typography>
        )}
        <Typography
          variant="caption"
          component="span"
          sx={{
            color: 'text.secondary',
            display: 'block',
            fontVariantNumeric: 'tabular-nums'
          }}>
          {text.code && `${text.code} · `}
          <span title={formatDateTime(item.createdAt)}>{formatRelativeTime(item.createdAt)}</span>
        </Typography>
      </Box>
    </>
  );

  const markRead = () => {
    if (unread) onMarkRead(item.id);
  };

  return (
    <Stack direction="row" sx={{
      alignItems: 'flex-start'
    }}>
      {item.assignmentId != null ? (
        <ButtonBase
          component={Link}
          to={`/assignments/${item.assignmentId}`}
          onClick={() => {
            markRead();
            onNavigate?.();
          }}
          sx={rowSx}
        >
          {body}
        </ButtonBase>
      ) : unread ? (
        <ButtonBase onClick={markRead} sx={rowSx}>
          {body}
        </ButtonBase>
      ) : (
        <Stack direction="row" sx={{ ...rowSx, '&:hover': undefined }}>
          {body}
        </Stack>
      )}
      {unread && (
        <Tooltip title="Mark as read">
          <span>
            <IconButton
              size="small"
              aria-label="Mark as read"
              disabled={markReadPending}
              onClick={markRead}
              sx={{ mt: 1, mr: 1.5 }}
            >
              <DoneIcon fontSize="small" />
            </IconButton>
          </span>
        </Tooltip>
      )}
    </Stack>
  );
}
