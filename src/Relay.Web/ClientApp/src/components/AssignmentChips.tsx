import { Stack, Typography } from '@mui/material';
import type { AssignmentState } from '../api/contracts';
import { stateColors, stateLabels } from '../lib/format';
import { StatusDot } from './StatusDot';

/**
 * Status is a dot plus a word in ink — not a filled chip.
 *
 * These were MUI `Chip`s carrying `color`, which put a blue, an amber, a green and a grey pill
 * on consecutive rows of a table. That is four colours doing the work one small mark does, and at
 * that density the colour stops reading as "the state" and starts reading as "a row". The dot
 * keeps the hue (a mark needs 3:1, which every status step clears) and the label stays in ink,
 * legible at any weight.
 */
export function StateChip({ state }: { state: AssignmentState }) {
  return (
    <Stack
      direction="row"
      spacing={0.75}
      sx={{
        alignItems: 'center',
        minWidth: 0
      }}>
      <StatusDot tone={stateColors[state]} />
      <Typography variant="body2" noWrap>
        {stateLabels[state]}
      </Typography>
    </Stack>
  );
}
