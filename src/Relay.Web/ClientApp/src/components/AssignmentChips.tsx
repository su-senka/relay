import { Chip } from '@mui/material';
import type { AssignmentPriority, AssignmentState } from '../api/contracts';
import { priorityColors, priorityLabels, stateColors, stateLabels } from '../lib/format';

export function StateChip({ state }: { state: AssignmentState }) {
  return <Chip size="small" color={stateColors[state]} label={stateLabels[state]} />;
}

export function PriorityChip({ priority }: { priority: AssignmentPriority }) {
  return <Chip size="small" variant="outlined" color={priorityColors[priority]} label={priorityLabels[priority]} />;
}
