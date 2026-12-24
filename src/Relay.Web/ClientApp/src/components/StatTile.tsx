import type { ReactNode } from 'react';
import { Box, ButtonBase, Stack, Typography, useTheme } from '@mui/material';
import { SubtleNumber } from './SubtleNumber';

/** A status hue. No tone, no dot: a figure that is not a state (department, On time) carries no mark. */
export type StatTone = 'info' | 'review' | 'danger' | 'done' | 'mutedMark';

/**
 * Label, value, and - for a status - a colour-coded dot. The value wears ink - identity comes from
 * the dot beside it - except when `alert` is set: an overdue count above zero takes the danger hue,
 * the same rule the department-wide overdue figure and the section cards follow. A number or text value
 * that changes on screen (another year, a refetch) swaps only the characters that changed.
 */
export function StatTile({
  label,
  value,
  tone,
  footnote,
  alert = false,
  onClick,
}: {
  label: string;
  value: ReactNode;
  tone?: StatTone;
  footnote?: ReactNode;
  alert?: boolean;
  onClick?: () => void;
}) {
  const theme = useTheme();
  const dot = tone ? theme.app.data[tone] : undefined;

  const body = (
    <Stack spacing={0.75} sx={{ width: '100%', alignItems: 'flex-start' }}>
      <Stack direction="row" spacing={0.875} sx={{
        alignItems: 'center'
      }}>
        {dot && (
          <Box
            aria-hidden
            sx={{ width: '0.625rem', height: '0.625rem', borderRadius: '50%', bgcolor: dot, flexShrink: 0 }}
          />
        )}
        <Typography variant="body2" sx={{
          color: 'text.secondary'
        }}>
          {label}
        </Typography>
      </Stack>
      <Typography variant="metric" component="div" sx={{ color: alert && dot ? dot : 'text.primary' }}>
        {typeof value === 'number' || typeof value === 'string' ? <SubtleNumber value={value} /> : value}
      </Typography>
      {footnote && (
        <Typography variant="caption" noWrap sx={{
          color: 'text.secondary'
        }}>
          {footnote}
        </Typography>
      )}
    </Stack>
  );

  if (!onClick) return <Box sx={{ px: 2.5, py: 2 }}>{body}</Box>;

  return (
    <ButtonBase
      onClick={onClick}
      sx={{
        width: '100%',
        px: 2.5,
        py: 2,
        // The row bleeds to the card's edges, so the hover wash is a flush rectangle: a rounded
        // one would leave notches against the card border.
        borderRadius: 0,
        justifyContent: 'flex-start',
        textAlign: 'left',
        transition: (t) => `background-color .16s ${t.app.easing}`,
        '&:hover': { bgcolor: 'action.hover' },
        '&.Mui-focusVisible': { outline: (t) => `2px solid ${t.app.data.focus}`, outlineOffset: -2 },
      }}
    >
      {body}
    </ButtonBase>
  );
}
