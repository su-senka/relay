import { Box, Link as MuiLink, Stack, Typography, useTheme } from '@mui/material';
import { Link } from 'react-router';
import type { SectionStatistics } from '../api/contracts';
import { statuses } from '../lib/format';

/** One figure that is also a link to its Tasks segment. It sits above the card's own link. */
function Metric({ value, label, to, section, color }: { value: number; label: string; to: string; section: string; color?: string }) {
  return (
    <MuiLink
      component={Link}
      to={to}
      underline="hover"
      color="inherit"
      aria-label={`${label}: ${value} – ${section}`}
      sx={{
        position: 'relative',
        zIndex: 1,
        minWidth: 0,
        display: 'block',
        borderRadius: '4px',
        '&:focus-visible': { outline: (t) => `2px solid ${t.app.data.focus}`, outlineOffset: 2 },
      }}
    >
      <Typography variant="h5" component="div" sx={{ color, lineHeight: 1.2, fontVariantNumeric: 'tabular-nums' }}>
        {value}
      </Typography>
      <Typography variant="caption" component="div" sx={{
        color: 'text.secondary'
      }}>
        {label}
      </Typography>
    </MuiLink>
  );
}

/**
 * A meter, not a chart: one ratio against its own limit. The fill carries severity and
 * the track is a lighter step of the same neutral, so state reads across the whole bar.
 *
 * Every number links to the Tasks segment it counts, filtered to this section; the rest of the card
 * is department. The card's link is the name, stretched over the
 * card, so the number links sit above it rather than inside it: no link within a link.
 */
export function SectionStatCard({ section }: { section: SectionStatistics }) {
  const theme = useTheme();
  // Canceled are left out of the rate: a cancelled task isn't work left undone.
  const base = section.totalAssignments - section.totalCanceledCount;
  const rate = base > 0 ? Math.round((section.totalCompletedCount / base) * 100) : null;

  // A rate is not a state, so it wears no state hue: ink, and red only when it is poor (under 40 %)
  //.
  const fill = rate !== null && rate < 40 ? theme.app.data.danger : theme.palette.text.primary;
  // The card counts every level, so its links open Tasks with "Flat list" on: the
  // segment there counts the same tasks.
  const list = `/assignments?ctr=${section.id}&sub=1`;

  return (
    <Box
      sx={{
        position: 'relative',
        height: '100%',
        p: 2.5,
        borderRadius: (t) => `${t.app.radius.card}px`,
        border: 1,
        borderColor: 'divider',
        bgcolor: 'background.paper',
        boxShadow: (t) => t.app.elevation.resting,
        // Twelve of these sit on one screen, so hover firms up the hairline and nothing moves;
        // lifting each card as the pointer crosses the grid is motion on a frequent interaction.
        transition: (t) => `border-color .16s ${t.app.easing}`,
        '&:hover': { borderColor: 'text.disabled' },
      }}
    >
      <Stack spacing={2}>
        <Stack
          direction="row"
          spacing={1}
          sx={{
            alignItems: 'baseline',
            justifyContent: 'space-between'
          }}>
          <MuiLink
            component={Link}
            to={list}
            underline="none"
            color="inherit"
            variant="subtitle2"
            sx={{
              minWidth: 0,
              overflowWrap: 'anywhere',
              // The stretched link: the whole card opens department.
              '&::after': { content: '""', position: 'absolute', inset: 0, borderRadius: 'inherit' },
              '&:focus-visible': { outline: 'none' },
              '&:focus-visible::after': {
                outline: (t) => `2px solid ${t.app.data.focus}`,
                outlineOffset: 2,
                borderRadius: (t) => `${t.app.radius.card}px`,
              },
            }}
          >
            {section.name}
          </MuiLink>
          <Typography
            variant="subtitle2"
            sx={{ color: fill, fontVariantNumeric: 'tabular-nums', flexShrink: 0 }}
          >
            {rate === null ? '–' : `${rate} %`}
          </Typography>
        </Stack>

        <Box
          sx={{
            height: 6,
            borderRadius: '3px',
            bgcolor: (t) => (t.palette.mode === 'dark' ? 'rgba(255,255,255,0.08)' : 'rgba(0,0,0,0.05)'),
            overflow: 'hidden',
          }}
        >
          <Box
            sx={{
              height: '100%',
              width: `${rate ?? 0}%`,
              minWidth: rate ? 6 : 0,
              bgcolor: fill,
              borderRadius: '0 3px 3px 0',
              transition: (t) => `width .45s ${t.app.easing}`,
            }}
          />
        </Box>

        <Stack direction="row" spacing={2.5}>
          <Metric value={section.totalAssignments} label="Total" to={list} section={section.name} />
          <Metric
            value={section.totalCompletedCount}
            label="Completed"
            to={`${list}&s=${statuses.completed.filter}`}
            section={section.name}
          />
          <Metric
            value={section.totalLateCount}
            label="Overdue"
            to={`${list}&s=${statuses.overdue.filter}`}
            section={section.name}
            color={section.totalLateCount > 0 ? theme.app.data.danger : undefined}
          />
        </Stack>
      </Stack>
    </Box>
  );
}
