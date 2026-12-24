import type { ReactNode } from 'react';
import { Box, Stack, Tooltip, Typography } from '@mui/material';

/**
 * One horizontal bar in a ranked list. The mark is thin, capped with a 4px round at
 * the data end and square at the baseline; the track is a lighter step of the same
 * neutral so the unfilled remainder still reads as part of the scale.
 */
export function HBar({
  label,
  value,
  max,
  color,
  trailing,
  tooltip,
  onClick,
  labelWidth = 7,
}: {
  label: ReactNode;
  value: number;
  max: number;
  color: string;
  trailing: ReactNode;
  tooltip?: string;
  onClick?: () => void;
  /** Width of the label column in rem, so it grows with the reader's text size. */
  labelWidth?: number;
}) {
  const pct = max > 0 ? Math.max(0, Math.min(100, (value / max) * 100)) : 0;

  const row = (
    <Stack
      direction="row"
      useFlexGap
      onClick={onClick}
      role={onClick ? 'button' : undefined}
      tabIndex={onClick ? 0 : undefined}
      onKeyDown={
        onClick
          ? (e) => {
              if (e.key === 'Enter' || e.key === ' ') {
                e.preventDefault();
                onClick();
              }
            }
          : undefined
      }
      sx={{
        alignItems: 'center',
        columnGap: 1.75,
        cursor: onClick ? 'pointer' : 'default',
        borderRadius: (t) => `${t.app.radius.control}px`,
        px: 1,
        mx: -1,
        py: 0.75,

        // Touch: a 44px row (rule 9).
        '@media (pointer: coarse)': onClick ? { minHeight: 44 } : undefined,

        transition: (t) => `background-color .16s ${t.app.easing}`,
        '&:hover': onClick ? { bgcolor: 'action.hover' } : undefined,
        '&:focus-visible': { outline: (t) => `2px solid ${t.app.data.focus}`, outlineOffset: 2 },

        // Label, bar and count need ~16rem side by side. Narrower (a phone at large text), the
        // label and count share a line and the bar runs full width beneath them.
        '@container (max-width: 16rem)': {
          flexWrap: 'wrap',
          rowGap: 0.5,
          '& > .hbar-label': { width: 'auto', flex: '1 1 auto' },
          '& > .hbar-track': { order: 3, flexBasis: '100%' },
        }
      }}>
      <Typography
        variant="body2"
        className="hbar-label"
        sx={{ width: `${labelWidth}rem`, flexShrink: 0, overflowWrap: 'anywhere' }}
      >
        {label}
      </Typography>
      <Box
        className="hbar-track"
        sx={{
          flexGrow: 1,
          height: 8,
          borderRadius: '4px',
          bgcolor: (t) => (t.palette.mode === 'dark' ? 'rgba(255,255,255,0.08)' : 'rgba(0,0,0,0.05)'),
          overflow: 'hidden',
        }}
      >
        <Box
          sx={{
            height: '100%',
            width: `${pct}%`,
            minWidth: value > 0 ? 8 : 0,
            bgcolor: color,
            borderRadius: '0 4px 4px 0',
            transition: (t) => `width .45s ${t.app.easing}`,
          }}
        />
      </Box>
      <Typography
        variant="body2"
        sx={{
          minWidth: '3.25rem',
          textAlign: 'right',
          fontVariantNumeric: 'tabular-nums',
          fontWeight: 600,
          flexShrink: 0,
        }}
      >
        {trailing}
      </Typography>
    </Stack>
  );

  // The row's own width decides its layout (container query), not the window's.
  return (
    <Box sx={{ containerType: 'inline-size' }}>
      {tooltip ? (
        <Tooltip title={tooltip} placement="top" followCursor>
          {row}
        </Tooltip>
      ) : (
        row
      )}
    </Box>
  );
}
