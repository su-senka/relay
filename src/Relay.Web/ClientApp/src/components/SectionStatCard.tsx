import { Card, CardActionArea, CardContent, LinearProgress, Stack, Typography } from '@mui/material';
import type { SectionStatistics } from '../api/contracts';


export function SectionStatCard({
  section,
  selected,
  onClick,
}: {
  section: SectionStatistics;
  selected: boolean;
  onClick: () => void;
}) {
  const completionRate =
    section.totalAssignments > 0 ? (section.totalCompletedCount / section.totalAssignments) * 100 : 0;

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
          <Typography variant="subtitle2" noWrap title={section.name}>
            {section.name}
          </Typography>
          <Stack direction="row" spacing={2} sx={{ my: 1 }}>
            <Stack alignItems="center">
              <Typography variant="h6" color="primary">
                {section.totalAssignments}
              </Typography>
              <Typography variant="caption" color="text.secondary">
                Celkem
              </Typography>
            </Stack>
            <Stack alignItems="center">
              <Typography variant="h6" sx={{ color: 'success.main' }}>
                {section.totalCompletedCount}
              </Typography>
              <Typography variant="caption" color="text.secondary">
                Splněno
              </Typography>
            </Stack>
            <Stack alignItems="center">
              <Typography variant="h6" sx={{ color: 'error.main' }}>
                {section.totalLateCount}
              </Typography>
              <Typography variant="caption" color="text.secondary">
                Po termínu
              </Typography>
            </Stack>
          </Stack>
          <LinearProgress
            variant="determinate"
            value={completionRate}
            color={completionRate >= 75 ? 'success' : completionRate >= 40 ? 'warning' : 'error'}
          />
        </CardContent>
      </CardActionArea>
    </Card>
  );
}
