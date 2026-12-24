import type { ReactNode } from 'react';
import { Stack, Typography } from '@mui/material';

/**
 * A quiet group label. Sections are separated by space, not by rules. It labels a group of
 * cards, so it sits one step above a card title (h5 over subtitle1) and no higher.
 */
export function SectionHeader({
  title,
  meta,
  action,
}: {
  title: string;
  meta?: ReactNode;
  action?: ReactNode;
}) {
  return (
    <Stack
      direction="row"
      spacing={2}
      sx={{
        alignItems: 'baseline',
        justifyContent: 'space-between',
        mb: 1.5,
        px: 0.25
      }}>
      <Stack
        direction="row"
        spacing={1.25}
        sx={{
          alignItems: 'baseline',
          minWidth: 0
        }}>
        <Typography variant="h5" component="h2">
          {title}
        </Typography>
        {meta && (
          <Typography variant="body2" noWrap sx={{
            color: 'text.secondary'
          }}>
            {meta}
          </Typography>
        )}
      </Stack>
      {action}
    </Stack>
  );
}
