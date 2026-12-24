import { Box, ButtonBase, Paper, Typography, useTheme } from '@mui/material';
import type { AssignmentParticipation, PersonalPick } from '../../api/contracts';
import { statuses, type StatusKey } from '../../lib/format';
import { isPicked, togglePick, type ParticipationCounts } from '../../lib/participation';

const order = [
  'ongoing',
  'review',
  'overdue',
  'completed',
  'canceled',
] as const satisfies readonly StatusKey[];
const countOf: Record<(typeof order)[number], keyof ParticipationCounts> = {
  ongoing: 'ongoing',
  review: 'inReview',
  overdue: 'overdue',
  completed: 'completed',
  canceled: 'canceled',
};

export interface RoleTile {
  participation: AssignmentParticipation | null;
  title: string;
  counts: ParticipationCounts | undefined;
}

const rowSx = {
  width: '100%',
  justifyContent: 'flex-start',
  textAlign: 'left',
  borderRadius: '6px',
  transition: (t: { app: { easing: string } }) => `background-color .16s ${t.app.easing}`,
  '&:hover': { bgcolor: 'action.hover' },
} as const;

/**
 * Personal view's roles as tiles. The total picks the role; each state
 * below it picks the role in that state. Any number of picks across tiles; the list shows rows
 * matching any of them. They are sibling buttons, not a button inside a card button, so each one
 * is its own tab stop with its own name.
 */
export function RoleTiles({
  tiles,
  picks,
  onChange,
}: {
  tiles: RoleTile[];
  picks: PersonalPick[];
  onChange: (picks: PersonalPick[]) => void;
}) {
  const theme = useTheme();
  const tone = (key: (typeof order)[number]) => theme.app.data[statuses[key].tone];

  return (
    // Columns follow the tiles' own width (a container query), not the window: the sidebar and a
    // docked inspector take room the window size does not know about.
    <Box sx={{ containerType: 'inline-size' }}>
      <Box
        role="group"
        aria-label="My roles"
        sx={{
          display: 'grid',
          gap: 1.5,
          gridTemplateColumns: 'repeat(2, minmax(0, 1fr))',
          '@container (min-width: 30em)': { gridTemplateColumns: 'repeat(3, minmax(0, 1fr))' },
          '@container (min-width: 56em)': { gridTemplateColumns: 'repeat(6, minmax(0, 1fr))' },
        }}
      >
        {tiles.map((tile) => {
          // "All"'s total is what no pick shows.
          const totalPicked =
            tile.participation === null ? picks.length === 0 : isPicked(picks, tile.participation, null);
          const selected = totalPicked || picks.some((p) => p.participation === tile.participation);
          const total = tile.counts?.total;
          return (
            <Paper
              key={tile.title}
              variant="outlined"
              sx={{
                p: 1,
                borderRadius: (t) => `${t.app.radius.card}px`,
                borderColor: selected ? 'text.primary' : undefined,
                bgcolor: selected ? 'action.selected' : undefined,
              }}
            >
              <ButtonBase
                aria-pressed={totalPicked}
                aria-label={`${tile.title}${total !== undefined ? ` ${total}` : ''}`}
                onClick={() => onChange(togglePick(picks, { participation: tile.participation, state: null }))}
                sx={{ ...rowSx, flexDirection: 'column', alignItems: 'flex-start', px: 1, py: 0.75 }}
              >
                <Typography variant="body2" sx={{
                  color: 'text.secondary'
                }}>
                  {tile.title}
                </Typography>
                <Typography variant="metric" component="div">
                  {total ?? '–'}
                </Typography>
              </ButtonBase>
              <Box component="ul" sx={{ listStyle: 'none', m: 0, p: 0 }}>
                {order.map((key) => {
                  const count = tile.counts?.[countOf[key]];
                  const active = isPicked(picks, tile.participation, statuses[key].filter);
                  const alert = key === 'overdue' && !!count;
                  return (
                    <li key={key}>
                      <ButtonBase
                        aria-pressed={active}
                        aria-label={`${tile.title}: ${statuses[key].label}${count !== undefined ? ` ${count}` : ''}`}
                        onClick={() =>
                          onChange(togglePick(picks, { participation: tile.participation, state: statuses[key].filter }))
                        }
                        sx={{
                          ...rowSx,
                          gap: 0.875,
                          px: 1,
                          minHeight: 28,
                          ...(active && { bgcolor: 'action.selected' }),
                        }}
                      >
                        <Box
                          aria-hidden
                          sx={{ width: '0.625rem', height: '0.625rem', borderRadius: '50%', bgcolor: tone(key), flexShrink: 0 }}
                        />
                        <Typography
                          variant="caption"
                          sx={{
                            color: 'text.secondary',
                            flexGrow: 1
                          }}>
                          {statuses[key].label}
                        </Typography>
                        <Typography
                          variant="caption"
                          sx={{
                            fontVariantNumeric: 'tabular-nums',
                            color: alert ? theme.app.data.danger : 'text.primary',
                          }}
                        >
                          {count ?? '–'}
                        </Typography>
                      </ButtonBase>
                    </li>
                  );
                })}
              </Box>
            </Paper>
          );
        })}
      </Box>
    </Box>
  );
}
