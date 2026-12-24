import { useEffect, useState } from 'react';
import { Link } from 'react-router';
import NotificationsNoneRoundedIcon from '@mui/icons-material/NotificationsNoneRounded';
import { Box, Button, Grid, IconButton, Skeleton, Stack, Typography } from '@mui/material';
import { CardStack } from '../components/CardStack';
import { NotificationBadge } from '../components/NotificationBadge';
import { PageHeader } from '../components/PageHeader';
import { PinToggle } from '../components/PinToggle';
import { QueryStateGate } from '../components/QueryStateGate';
import { ScrollFeed } from '../components/ScrollFeed';
import { SegmentedControl } from '../components/SegmentedControl';
import { StatTile } from '../components/StatTile';
import { StatusDot } from '../components/StatusDot';
import { Surface } from '../components/Surface';
import { useToast } from '../context/toast';
import { useShake } from '../hooks/useShake';
import type { MarkTone } from '../lib/deadline';

const sampleTasks: { id: number; name: string; meta: string; tone: MarkTone }[] = [
  { id: 1, name: 'Update the document routing policy', meta: 'FIN-12/2026 · by 21/11', tone: 'info' },
  { id: 2, name: 'Prepare the management meeting pack', meta: 'FIN-15/2026 · tomorrow', tone: 'approaching' },
  { id: 3, name: 'Review storage access rights', meta: 'FIN-9/2026 · 3 days overdue', tone: 'danger' },
  { id: 4, name: 'Evaluate the third-quarter onboarding training', meta: 'FIN-4/2026 · In review', tone: 'review' },
];

/**
 * Dev-only playground for the micro-interactions (`motion` in tokens): each one with a button to
 * set it off, since a notification can't be made to arrive on demand. Not routed in a build.
 */
export function MotionDemoPage() {
  const toast = useToast();
  const [unread, setUnread] = useState(0);
  const [figures, setFigures] = useState({ ongoing: 128, overdue: 4, rate: 86 });
  const [pinned, setPinned] = useState(false);
  const [segment, setSegment] = useState('vse');
  const [loading, setLoading] = useState(false);
  const shake = useShake<HTMLButtonElement>();

  useEffect(() => {
    if (!loading) return;
    const done = setTimeout(() => setLoading(false), 1200);
    return () => clearTimeout(done);
  }, [loading]);

  const nudge = (step: number) =>
    setFigures((f) => ({
      ongoing: Math.max(0, f.ongoing + step),
      overdue: Math.max(0, f.overdue + Math.sign(step)),
      rate: Math.min(100, Math.max(0, f.rate + Math.sign(step))),
    }));

  return (
    <Box sx={{ maxWidth: 1240, mx: 'auto' }}>
      <PageHeader title="Motion" subtitle="Transition samples. Development only." />
      <Grid container spacing={2.5}>
        <Grid size={{ xs: 12, md: 6 }}>
          <Surface title="Notification badge" subtitle="Slides in at an angle and pops; disappears at zero">
            <Stack
              direction="row"
              spacing={1.5}
              useFlexGap
              sx={{
                alignItems: 'center',
                flexWrap: 'wrap'
              }}>
              <IconButton aria-label={unread ? `Notifications, ${unread} unread` : 'Notifications'} sx={{ color: 'text.secondary', mr: 1 }}>
                <NotificationBadge count={unread}>
                  <NotificationsNoneRoundedIcon />
                </NotificationBadge>
              </IconButton>
              <Button variant="contained" onClick={() => setUnread((n) => n + 1)}>
                Add notification
              </Button>
              <Button color="inherit" onClick={() => setUnread(0)} disabled={unread === 0}>
                Read all
              </Button>
            </Stack>
          </Surface>
        </Grid>

        <Grid size={{ xs: 12, md: 6 }}>
          <Surface title="Pinning" subtitle="Pinning fills and bursts; unpinning just empties">
            <Stack direction="row" spacing={1.5} sx={{
              alignItems: 'center'
            }}>
              <PinToggle pinned={pinned} onToggle={() => setPinned((p) => !p)} />
              <Typography variant="body2" sx={{
                color: 'text.secondary'
              }}>
                {pinned ? 'Pinned' : 'Not pinned'}
              </Typography>
            </Stack>
          </Surface>
        </Grid>

        <Grid size={12}>
          <Surface
            title="Numbers"
            subtitle="Only the digits that changed move: up when it grew, down when it shrank"
            action={
              <Stack direction="row" spacing={1}>
                <Button size="small" color="inherit" onClick={() => nudge(-1)}>
                  Shrank
                </Button>
                <Button size="small" color="inherit" onClick={() => nudge(1)}>
                  Grew
                </Button>
                <Button size="small" color="inherit" onClick={() => nudge(Math.round(Math.random() * 400) - 200)}>
                  Random
                </Button>
              </Stack>
            }
          >
            <Box sx={{ mx: -2.5, display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(10rem, 1fr))' }}>
              <StatTile label="Ongoing" value={figures.ongoing} tone="info" />
              <StatTile label="Overdue" value={figures.overdue} tone="danger" alert={figures.overdue > 0} />
              <StatTile label="On time" value={`${figures.rate} %`} footnote="finished by the deadline" />
            </Box>
          </Surface>
        </Grid>

        <Grid size={{ xs: 12, md: 6 }}>
          <Surface title="Pinned" subtitle="Hover or tab to fan out the stack">
            <CardStack label="Pinned">
              {sampleTasks.map((t) => (
                <Stack key={t.id} direction="row" spacing={1}>
                  <Box aria-hidden sx={{ pt: '0.4rem', display: 'flex', flexShrink: 0 }}>
                    <StatusDot tone={t.tone} />
                  </Box>
                  <Box sx={{ minWidth: 0 }}>
                    <Typography component={Link} to="/my-work" variant="body2" sx={{ color: 'text.primary', fontWeight: 500, textDecoration: 'none', '&:hover': { textDecoration: 'underline' } }}>
                      {t.name}
                    </Typography>
                    <Typography variant="caption" component="div" sx={{
                      color: 'text.secondary'
                    }}>
                      {t.meta}
                    </Typography>
                  </Box>
                </Stack>
              ))}
            </CardStack>
          </Surface>
        </Grid>

        <Grid size={{ xs: 12, md: 6 }}>
          <Surface title="List in a card" subtitle="Rows at the edge rise and fade with the scroll" flush scroll sx={{ height: '20rem' }}>
            <ScrollFeed label="Sample list" fill sx={{ pb: 1 }}>
              {Array.from({ length: 24 }, (_, i) => (
                <Box component="li" key={i} sx={{ px: 2.5, py: 1 }}>
                  <Typography variant="body2" sx={{ fontWeight: 500 }}>
                    {`Task ${i + 1}`}
                  </Typography>
                  <Typography variant="caption" component="div" sx={{
                    color: 'text.secondary'
                  }}>
                    {`1000 26 ${String(i + 1).padStart(3, '0')} · in ${i + 1} days`}
                  </Typography>
                </Box>
              ))}
            </ScrollFeed>
          </Surface>
        </Grid>

        <Grid size={{ xs: 12, md: 6 }}>
          <Stack spacing={2.5}>
            <Surface title="Switch" subtitle="The backdrop slides to the picked option">
              <SegmentedControl
                label="Sample switch"
                value={segment}
                onChange={setSegment}
                segments={[
                  { value: 'all', label: 'All', count: 128 },
                  { value: 'ongoing', label: 'Ongoing', count: 96 },
                  { value: 'overdue', label: 'Overdue', count: 4 },
                  { value: 'completed', label: 'Completed', count: 28 },
                ]}
              />
            </Surface>

            <Surface title="Result message" subtitle="Rises and sharpens; leaves faster">
              <Stack direction="row" spacing={1.5}>
                <Button variant="contained" onClick={() => toast('Task pinned.')}>
                  Show message
                </Button>
                <Button color="inherit" onClick={() => toast.error("Couldn't save.")}>
                  Show error
                </Button>
              </Stack>
            </Surface>
          </Stack>
        </Grid>

        <Grid size={{ xs: 12, md: 6 }}>
          <Surface
            title="Loading"
            subtitle="The placeholder blurs out and the content sharpens in its place"
            action={
              <Button size="small" color="inherit" onClick={() => setLoading(true)} disabled={loading}>
                Reload
              </Button>
            }
          >
            <QueryStateGate isPending={loading} error={null} fallback={<Skeleton variant="rounded" height={96} />}>
              <Box sx={{ height: 96, display: 'flex', flexDirection: 'column', justifyContent: 'center' }}>
                <Typography variant="metric">42</Typography>
                <Typography variant="caption" sx={{
                  color: 'text.secondary'
                }}>
                  tasks completed this month
                </Typography>
              </Box>
            </QueryStateGate>
          </Surface>
        </Grid>

        <Grid size={{ xs: 12, md: 6 }}>
          <Surface title="Refused save" subtitle="The button shakes, the error is said in words">
            <Stack direction="row" spacing={1.5} sx={{
              alignItems: 'center'
            }}>
              <Button
                ref={shake.ref}
                className="relay-motion"
                variant="contained"
                onClick={shake.shake}
                onAnimationEnd={shake.onAnimationEnd}
                sx={shake.sx}
              >
                Save
              </Button>
              <Typography variant="body2" sx={{ color: (t) => t.app.data.danger }}>
                Please fix the highlighted fields.
              </Typography>
            </Stack>
          </Surface>
        </Grid>
      </Grid>
    </Box>
  );
}
