import type { ReactNode } from 'react';
import { Box, Paper, Stack, Typography } from '@mui/material';

/**
 * The single card primitive: hairline, soft ambient shadow, generous inner padding.
 * Every panel on a page uses it, so rhythm and corner geometry never drift.
 */
export function Surface({
  title,
  subtitle,
  action,
  padding = 2.5,
  flush = false,
  scroll = false,
  children,
  sx,
}: {
  title?: ReactNode;
  subtitle?: ReactNode;
  action?: ReactNode;
  padding?: number;
  /** Rows run edge to edge (a feed, a list); the header keeps its padding. */
  flush?: boolean;
  /**
   * The card has a height (`sx` sets it or caps it) and its body is a column that a `ScrollFeed
   * fill` scrolls inside, so a long list does not make the page long.
   */
  scroll?: boolean;
  children: ReactNode;
  sx?: object;
}) {
  return (
    <Paper
      variant="outlined"
      // A column, so content can fill a card that the grid stretches (the dashboard's all-clear
      // sections itself in the space instead of leaving it empty under one line).
      sx={{ borderRadius: (t) => `${t.app.radius.card}px`, height: '100%', display: 'flex', flexDirection: 'column', ...sx }}
    >
      {(title || action) && (
        // Title and action share a line while both fit; otherwise the action wraps under the
        // title (large text, narrow cards) instead of sliding over it.
        <Stack
          direction="row"
          useFlexGap
          sx={{
            alignItems: 'flex-start',
            justifyContent: 'space-between',
            flexWrap: 'wrap',
            columnGap: 2,
            rowGap: 1.5,
            px: padding,
            pt: padding,
            pb: subtitle ? 0.25 : 0
          }}>
          <Box sx={{ minWidth: 0, flex: '1 1 10rem', overflowWrap: 'break-word' }}>
            {title && (
              <Typography variant="subtitle1" component="h2">
                {title}
              </Typography>
            )}
            {subtitle && (
              <Typography variant="caption" component="div" sx={{
                color: 'text.secondary'
              }}>
                {subtitle}
              </Typography>
            )}
          </Box>
          {action}
        </Stack>
      )}
      <Box
        sx={{
          flexGrow: 1,
          ...(flush ? { pt: title || action ? 1.5 : 0 } : { p: padding, pt: title || action ? 2 : padding }),
          ...(scroll && { minHeight: 0, display: 'flex', flexDirection: 'column' }),
        }}
      >
        {children}
      </Box>
    </Paper>
  );
}
