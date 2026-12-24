import type { ReactNode } from 'react';
import { Stack, Typography } from '@mui/material';

/**
 * The large title that opens every page. Title and subtitle sit on one left edge with
 * the content below, so the whole view reads off a single alignment line.
 */
export function PageHeader({
  title,
  subtitle,
  actions,
}: {
  title: string;
  subtitle?: ReactNode;
  actions?: ReactNode;
}) {
  return (
    <Stack
      direction={{ xs: 'column', sm: 'row' }}
      spacing={2}
      sx={{
        alignItems: { xs: 'stretch', sm: 'flex-end' },
        justifyContent: 'space-between',
        mb: 3.5,
        px: 0.25
      }}>
      <Stack spacing={0.5} sx={{ minWidth: 0 }}>
        <Typography variant="h2" component="h1">
          {title}
        </Typography>
        {subtitle && (
          <Typography variant="body1" sx={{
            color: 'text.secondary'
          }}>
            {subtitle}
          </Typography>
        )}
      </Stack>
      {actions && (
        // Buttons keep their label on one line and wrap as whole buttons (a label broken inside a
        // tall button read as two buttons at large text).
        <Stack
          direction="row"
          useFlexGap
          sx={{
            flexWrap: 'wrap',
            gap: 1,
            flexShrink: 0,
            '& .MuiButton-root': { whiteSpace: 'nowrap' }
          }}>
          {actions}
        </Stack>
      )}
    </Stack>
  );
}
