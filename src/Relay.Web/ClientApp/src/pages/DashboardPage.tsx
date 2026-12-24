import CheckRoundedIcon from '@mui/icons-material/CheckRounded';
import ChevronRightRoundedIcon from '@mui/icons-material/ChevronRightRounded';
import {
  Box,
  ButtonBase,
  Divider,
  Grid,
  Link as MuiLink,
  Skeleton,
  Stack,
  Typography,
  useTheme,
} from '@mui/material';
import { useQuery } from '@tanstack/react-query';
import { Link, useNavigate } from 'react-router';
import { assignmentsApi } from '../api/clients/assignments';
import { sectionsApi } from '../api/clients/sections';
import type { AssignmentStateCounts, PersonalAssignmentsCounts, PersonRef } from '../api/contracts';
import { SectionStatCard } from '../components/SectionStatCard';
import { HBar } from '../components/HBar';
import { PageHeader } from '../components/PageHeader';
import { QueryStateGate } from '../components/QueryStateGate';
import { ScrollFeed } from '../components/ScrollFeed';
import { SectionHeader } from '../components/SectionHeader';
import { StatTile } from '../components/StatTile';
import { Surface } from '../components/Surface';
import { TrendChart } from '../components/TrendChart';
import { useChosenDepartment } from '../context/department';
import { useSelectedYear } from '../context/year';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { deadlineText } from '../lib/deadline';
import { formatAssignmentCode, statuses, type StatusKey } from '../lib/format';
import { plural } from '../lib/plural';
import { lateRequest, oldestFirst } from './assignments/lateRequest';
import { defaultSort, emptyView, toRequest } from './assignments/listView';

const statusOrder = ['ongoing', 'review', 'overdue', 'completed', 'canceled'] as const satisfies readonly StatusKey[];

/** Which field of the state counts each status bar shows. */
const countOf: Record<(typeof statusOrder)[number], keyof AssignmentStateCounts> = {
  ongoing: 'ongoing',
  review: 'inReview',
  overdue: 'overdue',
  completed: 'completed',
  canceled: 'canceled',
};

/** Every state, in the status order, then department: the five add up to it. */
const personalTotalOf = {
  ongoing: 'totalOngoing',
  review: 'totalInReview',
  overdue: 'totalOverdue',
  completed: 'totalCompleted',
  canceled: 'totalCanceled',
} as const satisfies Record<(typeof statusOrder)[number], keyof PersonalAssignmentsCounts>;
const personalCards = [
  ...statusOrder.map((key) => ({
    key: personalTotalOf[key],
    label: statuses[key].label,
    tone: statuses[key].tone,
    to: `/personal?s=${statuses[key].filter}`,
  })),
  { key: 'totalCount', label: 'Total', tone: undefined, to: '/personal' },
] as const;

/**
 * Six tiles in 2, 3 or 6 columns by the card's own width; a hairline between neighbours and
 * between rows. Six divides evenly, so every row is full.
 */
const hairline = (side: 'Left' | 'Top') => ({ [`border${side}Width`]: 1 });
const personalGridSx = {
  containerType: 'inline-size',
  '& > ul': {
    listStyle: 'none',
    m: 0,
    p: 0,
    display: 'grid',
    gridTemplateColumns: 'repeat(2, minmax(0, 1fr))',
  },
  '& > ul > li': { borderColor: 'divider', borderStyle: 'solid', borderWidth: 0 },
  '& > ul > li:nth-of-type(2n)': hairline('Left'),
  '& > ul > li:nth-of-type(n+3)': hairline('Top'),
  '@container (min-width: 30em)': {
    '& > ul': { gridTemplateColumns: 'repeat(3, minmax(0, 1fr))' },
    // Same specificity as the narrower rules, so it clears them.
    '& > ul > li:nth-of-type(n)': { borderWidth: 0 },
    '& > ul > li:not(:nth-of-type(3n+1))': hairline('Left'),
    '& > ul > li:nth-of-type(n+4)': hairline('Top'),
  },
  '@container (min-width: 56em)': {
    '& > ul': { gridTemplateColumns: 'repeat(6, minmax(0, 1fr))' },
    // Same specificity as the narrower rules, so it clears them.
    '& > ul > li:nth-of-type(n)': { borderWidth: 0 },
    '& > ul > li:not(:first-of-type)': hairline('Left'),
  },
} as const;

/** The rows "Needs attention" shows; the rest scroll, the number above counts them all. */
const ATTENTION_ROWS = 10;

/** First Solver, and how many more. */
function solverLabel(solvers: PersonRef[]): string {
  if (solvers.length === 0) return '';
  return solvers.length === 1 ? solvers[0].displayName : `${solvers[0].displayName} +${solvers.length - 1}`;
}

/** Placeholder heights match the loaded content, so cards do not jump as queries resolve. */
function Placeholder({ height }: { height: number }) {
  return <Skeleton variant="rounded" height={height} sx={{ borderRadius: (t) => `${t.app.radius.control}px` }} />;
}

/** "Show more" link with a trailing chevron, at least 28px tall (44px on touch). */
function MoreLink({ to, children }: { to: string; children: string }) {
  return (
    <MuiLink
      component={Link}
      to={to}
      variant="body2"
      underline="none"
      sx={{
        display: 'inline-flex',
        alignItems: 'center',
        minHeight: 28,
        '@media (pointer: coarse)': { minHeight: 44 },
        fontWeight: 600,
        whiteSpace: 'nowrap',
        '&:hover': { textDecoration: 'underline' },
      }}
    >
      {children}
      <ChevronRightRoundedIcon fontSize="small" />
    </MuiLink>
  );
}

/**
 * Nothing overdue. The card is stretched to the height of the two beside it, so instead of one
 * line over an empty card it says the good news calmly, centred: a neutral check (green means
 * Completed, and nothing here is completed), what it means, and where to look next.
 */
function AllClear({ departmentLabel }: { departmentLabel: string }) {
  return (
    <Stack
      spacing={1.5}
      sx={{
        alignItems: 'center',
        justifyContent: 'center',
        height: '100%',
        py: 4,
        textAlign: 'center'
      }}>
      <Box
        aria-hidden
        sx={{
          width: 56,
          height: 56,
          borderRadius: '50%',
          display: 'grid',
          placeItems: 'center',
          bgcolor: 'action.hover',
          color: 'text.secondary',
          mb: 0.5,
        }}
      >
        <CheckRoundedIcon sx={{ fontSize: '1.75rem' }} />
      </Box>
      <Box>
        <Typography variant="subtitle1" component="p">
          All on time
        </Typography>
        <Typography
          variant="body2"
          sx={{
            color: 'text.secondary',
            mt: 0.25
          }}>
          {departmentLabel ? `No task in ${departmentLabel} is overdue.` : 'No task is overdue.'}
        </Typography>
      </Box>
      <MoreLink to={`/assignments?s=${statuses.ongoing.filter}`}>Show ongoing tasks</MoreLink>
    </Stack>
  );
}

export function DashboardPage() {
  const { data: department } = useChosenDepartment();
  const { year } = useSelectedYear();
  const navigate = useNavigate();
  const theme = useTheme();
  useDocumentTitle('Dashboard');

  const data = theme.app.data;

  const counts = useQuery({
    queryKey: ['assignments', 'personal-counts'],
    queryFn: () => assignmentsApi.personalCounts(),
  });

  // "State tasks": the bars count every level (sub-assignments too), the line above them the
  // top-level assignments in every state. States are disjoint (Ongoing excludes Overdue),
  // so the bars add up. State counts follow the request's levels, so the
  // bars ask for every level and the top-level number is the plain list's count.
  const stateCounts = useQuery({
    queryKey: ['assignments', 'state-counts', 'dashboard', department?.id, year],
    queryFn: async () => {
      const request = toRequest(emptyView, department!.id, year, { skip: 0, take: 0 }, false);
      const [allLevels, topLevel] = await Promise.all([
        assignmentsApi.stateCounts({ ...request, includeSubAssignments: true }),
        assignmentsApi.list({ ...request, take: 1 }),
      ]);
      return { allLevels, topLevelTotal: topLevel.count };
    },
    enabled: department !== undefined,
    staleTime: 5 * 60_000,
  });

  const statusCounts = statusOrder.map((key) => ({
    key,
    ...statuses[key],
    count: stateCounts.data?.allLevels[countOf[key]] ?? 0,
  }));
  const statusMax = Math.max(1, ...statusCounts.map((s) => s.count));
  const topLevelTotal = stateCounts.data?.topLevelTotal ?? 0;

  const statistics = useQuery({
    queryKey: ['sections', 'statistics', department?.id, year],
    queryFn: () =>
      sectionsApi.statistics({ year, departmentId: department!.id, sectionIds: [], returnAllSections: true }),
    enabled: department !== undefined,
    staleTime: 5 * 60_000,
  });

  // "Needs attention" is "Overdue tasks" for the dashboard's year: every overdue assignment
  // at every level, the longest overdue first. Same request as the page "Show all" opens, so
  // the number here is the number there.
  const overdue = useQuery({
    queryKey: ['assignments', 'attention', 'dashboard', department?.id, year],
    queryFn: () =>
      assignmentsApi.list(lateRequest({ ...emptyView, ...oldestFirst }, department!.id, year, { skip: 0, take: ATTENTION_ROWS })),
    enabled: department !== undefined,
    staleTime: 5 * 60_000,
  });
  const overdueCount = overdue.data?.count ?? 0;

  const trend = useQuery({
    queryKey: ['assignments', 'completion-trend', department?.id, year],
    queryFn: () => assignmentsApi.completionTrend(department!.id, year),
    enabled: department !== undefined,
    staleTime: 5 * 60_000,
  });
  const trendTotal = trend.data?.months.reduce((sum, m) => sum + m.completed, 0) ?? 0;
  const createdTotal = trend.data?.months.reduce((sum, m) => sum + m.created, 0) ?? 0;

  // Sorted here, whatever the database collation is.
  const sections = [...(statistics.data?.sectionList ?? [])].sort((a, b) => a.name.localeCompare(b.name, 'en'));

  const departmentLabel = department ? `${department.abbreviation || department.departmentName}` : '';

  return (
    <Box sx={{ maxWidth: 1240, mx: 'auto' }}>
      <PageHeader title="Dashboard" subtitle={departmentLabel ? `${departmentLabel} · ${year}` : `${year}`} />

      {/* One gutter (20px) between every card, one section gap (32px) before the sections.
          The overdue list is the tall card, so it spans the two short ones beside it; a 2×2 grid
          left "My tasks" stretched to the list's height with half of it empty. Narrow screens
          stack them in reading order: mine, attention, status. */}
      <Box
        sx={{
          display: 'grid',
          gap: 2.5,
          mb: 2.5,
          gridTemplateColumns: { xs: '1fr', md: '7fr 5fr' },
          gridTemplateAreas: { xs: '"mine" "attention" "status"', md: '"mine attention" "status attention"' },
        }}
      >
        <Box sx={{ gridArea: 'mine', minWidth: 0 }}>
          <Surface title="My tasks" subtitle="Across departments, years and roles">
            <QueryStateGate isPending={counts.isPending} error={counts.error} fallback={<Placeholder height={92} />}>
              <Box sx={{ mx: -2.5, ...personalGridSx }}>
                <Box component="ul">
                  {personalCards.map((card) => {
                    const value = counts.data?.[card.key] ?? 0;
                    return (
                      <li key={card.key}>
                        <StatTile
                          label={card.label}
                          value={value}
                          tone={card.tone}
                          alert={card.tone === 'danger' && value > 0}
                          onClick={() => navigate(card.to)}
                        />
                      </li>
                    );
                  })}
                </Box>
              </Box>
            </QueryStateGate>
          </Surface>
        </Box>

        <Box sx={{ gridArea: 'attention', minWidth: 0 }}>
          <Surface title="Needs attention" subtitle={departmentLabel ? `Overdue tasks · ${departmentLabel}` : 'Overdue tasks'}>
            <QueryStateGate isPending={overdue.isPending} error={overdue.error} fallback={<Placeholder height={92} />}>
              {overdueCount === 0 ? (
                <AllClear departmentLabel={departmentLabel} />
              ) : (
                <Stack spacing={2} sx={{ height: '100%' }}>
                  <Stack
                    direction="row"
                    useFlexGap
                    sx={{
                      alignItems: 'flex-end',
                      flexWrap: 'wrap',
                      columnGap: 1.5
                    }}>
                    <Typography variant="metricLead" component="div" sx={{ color: data.danger }}>
                      {overdueCount}
                    </Typography>
                    <MoreLink to={`/late?y=${year}`}>Show all</MoreLink>
                  </Stack>

                  {/* The card keeps the height the two cards beside it give it; the rows scroll
                      inside. The absolute inner box adds no height of its own to the grid. Stacked
                      on a phone there is nothing beside it, so the box is capped at ~4 rows, in rem so
                      that it still holds ~4 rows with larger text. */}
                  <Box sx={{ flex: 1, minHeight: { md: 0 }, position: 'relative' }}>
                    <ScrollFeed
                      label="Overdue tasks"
                      maxHeight={{ xs: '16rem', md: 'none' }}
                      sx={{ position: { md: 'absolute' }, inset: 0, mx: -1, px: 1 }}
                    >
                      {overdue.data?.results.map((a, index) => {
                        const own = deadlineText(a.dateOfExpectedCompletion, a.state);
                        const solver = solverLabel(a.solverList);
                        return (
                          <li key={a.id}>
                            {index > 0 && <Divider />}
                              <ButtonBase
                              component={Link}
                              to={`/assignments/${a.id}`}
                              sx={{
                                display: 'flex',
                                alignItems: 'center',
                                gap: 1.5,
                                flexShrink: 0,
                                width: 'calc(100% + 16px)',
                                mx: -1,
                                px: 1,
                                py: 1,
                                textAlign: 'left',
                                borderRadius: (t) => `${t.app.radius.control}px`,
                                transition: (t) => `background-color .16s ${t.app.easing}`,
                                '&:hover': { bgcolor: 'action.hover' },
                                '&.Mui-focusVisible': { outline: (t) => `2px solid ${t.app.data.focus}`, outlineOffset: -2 },
                              }}
                            >
                              <Box sx={{ minWidth: 0, flex: 1 }}>
                                <Typography
                                  variant="body2"
                                  sx={{
                                    fontWeight: 500,
                                    display: '-webkit-box',
                                    WebkitLineClamp: 2,
                                    WebkitBoxOrient: 'vertical',
                                    overflow: 'hidden',
                                    overflowWrap: 'anywhere',
                                  }}
                                >
                                  {formatAssignmentCode(a.code)} — {a.name}
                                </Typography>
                                <Typography variant="caption" sx={{ color: data.danger }}>
                                  {own.text}
                                </Typography>
                              </Box>
                              {solver && (
                                <Typography
                                  variant="body2"
                                  title={`Solver: ${a.solverList.map((s) => s.displayName).join(', ')}`}
                                  sx={{ fontWeight: 600, textAlign: 'right', flexShrink: 0, maxWidth: '40%', overflowWrap: 'anywhere' }}
                                >
                                  {solver}
                                </Typography>
                              )}
                            </ButtonBase>
                          </li>
                        );
                      })}
                    </ScrollFeed>
                  </Box>
                </Stack>
              )}
            </QueryStateGate>
          </Surface>
        </Box>

        <Box sx={{ gridArea: 'status', minWidth: 0 }}>
          <Surface title="Task state" subtitle={`Department ${departmentLabel}`}>
            <QueryStateGate isPending={stateCounts.isPending} error={stateCounts.error} fallback={<Placeholder height={200} />}>
              {/* A bare /assignments would restore the remembered view; the explicit default sort
                  opens the default one ("All"), whose number this is. */}
              <MoreLink to={`/assignments?sb=${defaultSort}`}>
                {`${topLevelTotal} top-level ${plural(topLevelTotal, ['task', 'tasks'])}`}
              </MoreLink>
              <Stack spacing={0.25} sx={{ mt: 1 }}>
                {statusCounts.map((s) => (
                  <HBar
                    key={s.key}
                    label={s.label}
                    value={s.count}
                    max={statusMax}
                    color={data[s.tone]}
                    trailing={s.count}
                    onClick={() => navigate(`/assignments?s=${s.filter}`)}
                  />
                ))}
              </Stack>
            </QueryStateGate>
          </Surface>
        </Box>
      </Box>

      <Box sx={{ mb: 4 }}>
          <Surface title="Tasks over time" subtitle={`${trendTotal} completed · ${createdTotal} created in ${year}`}>
            <QueryStateGate isPending={trend.isPending} error={trend.error} fallback={<Placeholder height={148} />}>
              {trendTotal === 0 && createdTotal === 0 ? (
                <Typography
                  variant="body2"
                  sx={{
                    color: 'text.secondary',
                    py: 4,
                    textAlign: 'center'
                  }}>
                  No tasks were created or completed this year yet.
                </Typography>
              ) : (
                <TrendChart data={trend.data?.months ?? []} />
              )}
            </QueryStateGate>
          </Surface>
      </Box>

      <SectionHeader title="Sections" meta={`${sections.length} ${plural(sections.length, ['section', 'sections'])} · ${year}`} />
      <QueryStateGate
        isPending={statistics.isPending}
        error={statistics.error}
        fallback={
          <Grid container spacing={2.5}>
            {[0, 1, 2, 3].map((i) => (
              <Grid key={i} size={{ xs: 12, sm: 6, md: 4, lg: 3 }}>
                <Skeleton variant="rounded" height={132} sx={{ borderRadius: (t) => `${t.app.radius.card}px` }} />
              </Grid>
            ))}
          </Grid>
        }
      >
        <Grid container spacing={2.5}>
          {sections.map((section) => (
            <Grid key={section.id} size={{ xs: 12, sm: 6, md: 4, lg: 3 }}>
              <SectionStatCard section={section} />
            </Grid>
          ))}
        </Grid>
      </QueryStateGate>
    </Box>
  );
}
