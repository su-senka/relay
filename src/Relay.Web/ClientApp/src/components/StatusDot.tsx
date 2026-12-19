import { Box } from '@mui/material';
import type { MarkTone } from '../lib/deadline';

/**
 * The status mark beside a label: 10 px (0.625rem, so it follows the text size), the state's hue,
 * never the only signal. Decorative to screen readers:
 * the label next to it says the same.
 */
export function StatusDot({ tone }: { tone: MarkTone }) {
  return (
    <Box
      component="span"
      aria-hidden
      sx={{
        display: 'inline-block',
        width: '0.625rem',
        height: '0.625rem',
        borderRadius: '50%',
        flexShrink: 0,
        bgcolor: (t) => t.app.data[tone],
      }}
    />
  );
}
