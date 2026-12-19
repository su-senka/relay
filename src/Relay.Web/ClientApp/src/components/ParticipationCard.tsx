import { ButtonBase, Card, CardActionArea, CardContent, Stack, Typography } from '@mui/material';
import { AssignmentStateFilter } from '../api/contracts';

export interface ParticipationCounts {
  total: number;
  ongoing: number;
  overdue: number;
  completed: number;
  canceled: number;
}

const subCounts: { key: keyof ParticipationCounts; state: AssignmentStateFilter; label: string; color: string }[] = [
  { key: 'ongoing', state: AssignmentStateFilter.Ongoing, label: 'Probíhá', color: 'info.main' },
  { key: 'overdue', state: AssignmentStateFilter.Overdue, label: 'Po termínu', color: 'error.main' },
  { key: 'completed', state: AssignmentStateFilter.Completed, label: 'Splněno', color: 'success.main' },
  { key: 'canceled', state: AssignmentStateFilter.Canceled, label: 'Zrušeno', color: 'text.secondary' },
];


export function ParticipationCard({
  title,
  counts,
  selected,
  onClick,
  onSelectState,
  activeStates,
}: {
  title: string;
  counts: ParticipationCounts;
  selected: boolean;
  onClick: () => void;
  onSelectState?: (state: AssignmentStateFilter) => void;
  activeStates?: AssignmentStateFilter[];
}) {
  return (
    <Card
      variant="outlined"
      sx={{
        borderColor: selected ? 'primary.main' : undefined,
        borderWidth: selected ? 2 : 1,
        bgcolor: selected ? 'action.selected' : undefined,
        height: '100%',
      }}
    >
      <CardActionArea onClick={onClick} sx={{ height: '100%' }}>
        <CardContent>
          <Typography variant="subtitle2" color="text.secondary">
            {title}
          </Typography>
          <Typography variant="h4">{counts.total}</Typography>
          <Stack direction="row" spacing={1.5} sx={{ mt: 0.5, flexWrap: 'wrap' }}>
            {subCounts.map(({ key, state, label, color }) => {
              const isActive = selected && activeStates?.length === 1 && activeStates[0] === state;
              const content = (
                <Typography variant="caption" sx={{ color, fontWeight: isActive ? 700 : undefined }}>
                  {label} {counts[key]}
                </Typography>
              );
              if (!onSelectState) return content;
              return (
                <ButtonBase
                  key={key}
                  onClick={(e) => {
                    e.stopPropagation();
                    onSelectState(state);
                  }}
                  sx={{
                    borderRadius: 0.5,
                    px: 0.5,
                    mx: -0.5,
                    ...(isActive && { bgcolor: 'action.selected' }),
                  }}
                >
                  {content}
                </ButtonBase>
              );
            })}
          </Stack>
        </CardContent>
      </CardActionArea>
    </Card>
  );
}
