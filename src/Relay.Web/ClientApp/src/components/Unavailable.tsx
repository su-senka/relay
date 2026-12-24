import type { ReactNode } from 'react';
import type { SvgIconComponent } from '@mui/icons-material';
import { Box, Stack, Typography } from '@mui/material';
import { useDocumentTitle } from '../hooks/useDocumentTitle';

/**
 * A whole page that can't show what was asked for: not found, no access, a crash. Apple's
 * "content unavailable" view: one symbol, a title that says what happened, one sentence on why or
 * what to do, one way on. It replaces the page header; there is nothing else on the page.
 */
export function Unavailable({
  icon: Icon,
  title,
  message,
  action,
  detail,
}: {
  icon: SvgIconComponent;
  title: string;
  message: string;
  action?: ReactNode;
  /** Small print for support, e.g. a technical error message. */
  detail?: string;
}) {
  useDocumentTitle(title);

  return (
    <Stack
      spacing={1.5}
      sx={{
        alignItems: 'center',
        mt: { xs: 6, sm: '12vh' },
        mx: 'auto',
        maxWidth: 440,
        textAlign: 'center'
      }}>
      <Icon aria-hidden sx={{ fontSize: 48, color: 'text.secondary', opacity: 0.6 }} />
      <Typography variant="h3" component="h1">
        {title}
      </Typography>
      <Typography variant="body1" sx={{
        color: 'text.secondary'
      }}>
        {message}
      </Typography>
      {action && <Box sx={{ pt: 1.5 }}>{action}</Box>}
      {detail && (
        <Typography
          variant="caption"
          sx={{
            color: 'text.secondary',
            pt: 2,
            overflowWrap: 'anywhere'
          }}>
          {detail}
        </Typography>
      )}
    </Stack>
  );
}
