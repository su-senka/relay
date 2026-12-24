import type { ReactNode } from 'react';
import InboxIcon from '@mui/icons-material/Inbox';
import { Stack, Typography } from '@mui/material';

/**
 * Nothing to show. Say what to do next: pass the `action` that creates the first item.
 * `compact` is for a section inside a page (no attachments yet, no history): one quiet line, not
 * a 300px illustration that pushes the next section off screen.
 */
export function EmptyState({
  message = 'Nothing to show.',
  action,
  compact = false,
}: {
  message?: ReactNode;
  action?: ReactNode;
  compact?: boolean;
}) {
  if (compact) {
    return (
      <Stack
        direction="row"
        spacing={1.5}
        sx={{
          alignItems: 'center',
          py: 1
        }}>
        <Typography variant="body2" sx={{
          color: 'text.secondary'
        }}>
          {message}
        </Typography>
        {action}
      </Stack>
    );
  }

  return (
    <Stack
      spacing={1.5}
      sx={{
        alignItems: 'center',
        py: 6,
        color: 'text.secondary'
      }}>
      <InboxIcon fontSize="large" />
      <Typography>{message}</Typography>
      {action}
    </Stack>
  );
}
