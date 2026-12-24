import { useEffect, useState, type ReactNode } from 'react';
import ArrowBackRoundedIcon from '@mui/icons-material/ArrowBackRounded';
import BlockRoundedIcon from '@mui/icons-material/BlockRounded';
import PrintOutlinedIcon from '@mui/icons-material/PrintOutlined';
import SearchOffRoundedIcon from '@mui/icons-material/SearchOffRounded';
import { Box, Button, ButtonBase, Link as MuiLink, Skeleton, Stack, Typography } from '@mui/material';
import { useInfiniteQuery, useQuery, useQueryClient } from '@tanstack/react-query';
import { Link, useNavigate, useParams } from 'react-router';
import {
  peopleApi,
  type OverviewPeriod,
  type PersonOverview,
  type PersonRole,
  type PersonWorkStatus,
  type Spread,
} from '../api/clients/people';
import { teamsApi } from '../api/clients/teams';
import { ApiError } from '../api/http';
import { PageHeader } from '../components/PageHeader';
import { SegmentedControl } from '../components/SegmentedControl';
import { StatTile } from '../components/StatTile';
import { Surface } from '../components/Surface';
import { useSelectedYear } from '../context/year';
import { ActivitySection } from '../components/ActivitySection';
import { Unavailable } from '../components/Unavailable';
import { useToast } from '../context/toast';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { deadlineColor, deadlineText } from '../lib/deadline';
import { assignmentStateLabel, currentYear, formatAssignmentCode } from '../lib/format';
import { plural } from '../lib/plural';
import { AdminList } from './admin/shared';
import { DepartmentMembership } from './person/DepartmentMembership';
import { PRINT_MAX_ROWS } from './assignments/useListPage';

const PAGE = 25;

// As Detail names the people (People, "Created by").
const roleLabels: Record<PersonRole, string> = {
  Created: 'Created by',
  Responsible: 'Responsible',
  Solver: 'Solver',
  Coworker: 'Coworker',
  Informed: 'Informed',
};
const roleOrder: PersonRole[] = ['Responsible', 'Solver', 'Coworker', 'Informed', 'Created'];

const periods: { key: string; label: string; value: OverviewPeriod }[] = [
  { key: '3', label: '3 months', value: { months: 3 } },
  { key: '6', label: '6 months', value: { months: 6 } },
  { key: '12', label: '12 months', value: { months: 12 } },
  { key: 'year', label: `Year ${currentYear}`, value: { year: currentYear } },
];

/** The teams the person is in that the viewer may see; nothing when none. */
function Teams({ guid }: { guid: string }) {
  const teams = useQuery({ queryKey: ['teams', 'person', guid], queryFn: () => teamsApi.ofPerson(guid) });
  if (!teams.data?.length) return null;
  return (
    <Surface title="Teams" sx={{ height: 'auto' }}>
      <AdminList label="Teams" isPending={false} error={null} empty={null}>
        {teams.data.map((g) => (
          <li key={g.id}>
            <ButtonBase
              component={Link}
              to={`/teams/${g.id}`}
              sx={{ width: '100%', justifyContent: 'space-between', gap: 2, textAlign: 'left', px: 2.5, py: 1.25, '&:hover': { bgcolor: 'action.hover' } }}
            >
              <Typography variant="body2" component="span" sx={{ overflowWrap: 'anywhere' }}>
                {g.name}
              </Typography>
              <Typography
                variant="caption"
                component="span"
                sx={{
                  color: 'text.secondary',
                  flexShrink: 0
                }}>
                {g.departmentAbbreviation || g.departmentCode} · {g.memberCount} {plural(g.memberCount, ['member', 'members'])}
              </Typography>
            </ButtonBase>
          </li>
        ))}
      </AdminList>
    </Surface>
  );
}

const percent = (rate: number | null) => (rate === null ? '–' : `${Math.round(rate * 100)} %`);
const days = (value: number | null) => (value === null ? '–' : `${Math.round(value)} ${plural(Math.round(value), ['day', 'days'])}`);

/** One comparison row: the person's own figure beside the department's median and range, never a rank. */
function CompareRow({ label, own, spread, format }: { label: string; own: number | null; spread: Spread | null; format: (v: number | null) => string }) {
  return (
    <Stack
      direction="row"
      spacing={2}
      useFlexGap
      sx={{
        justifyContent: 'space-between',
        alignItems: 'baseline',
        flexWrap: 'wrap'
      }}>
      <Typography variant="body2">{label}</Typography>
      <Typography variant="body2" sx={{ fontVariantNumeric: 'tabular-nums' }}>
        <strong>{format(own)}</strong>
        <Box component="span" sx={{ color: 'text.secondary' }}>
          {' '}
          · department: median {spread ? format(spread.median) : '–'}
          {spread ? ` (${format(spread.min)} to ${format(spread.max)})` : ''}
        </Box>
      </Typography>
    </Stack>
  );
}

function Comparison({ overview }: { overview: PersonOverview }) {
  const { comparison, stats } = overview;

  return (
    <Surface
      title="Compared with the department"
      subtitle="The median and range of people in the department, no ranking. Counts only tasks they are responsible for."
    >
      {comparison === null ? (
        <Typography variant="body2" sx={{
          color: 'text.secondary'
        }}>
          The comparison shows once at least 5 people in the department have data. Otherwise it would give away individual figures.
        </Typography>
      ) : (
        <Stack spacing={1.25}>
          <CompareRow label="Ongoing tasks" own={stats.ongoing} spread={comparison.ongoing} format={(v) => String(v ?? '–')} />
          <CompareRow label="Overdue" own={stats.overdue} spread={comparison.overdue} format={(v) => String(v ?? '–')} />
          <CompareRow label="Completed on time" own={stats.onTimeRate} spread={comparison.onTimeRate} format={percent} />
          <CompareRow label="Time to complete" own={stats.medianDaysToClose} spread={comparison.medianDaysToClose} format={days} />
          <Typography variant="caption" sx={{
            color: 'text.secondary'
          }}>
            Compared with {comparison.people} {plural(comparison.people, ['person', 'people'])} with data.
          </Typography>
        </Stack>
      )}
    </Surface>
  );
}

function AssignmentList({ guid }: { guid: string }) {
  const [role, setRole] = useState<PersonRole | null>(null);
  const [status, setStatus] = useState<PersonWorkStatus>('Ongoing');

  const queryClient = useQueryClient();
  const toast = useToast();
  const queryKey = ['people', guid, 'assignments', role, status];
  const list = useInfiniteQuery({
    queryKey,
    queryFn: ({ pageParam }) => peopleApi.assignments(guid, { role, status, skip: pageParam, take: PAGE }),
    initialPageParam: 0,
    getNextPageParam: (last, all) => {
      const loaded = all.reduce((n, p) => n + p.items.length, 0);
      return loaded < last.totalCount ? loaded : undefined;
    },
  });

  const first = list.data?.pages[0];
  const items = list.data?.pages.flatMap((p) => p.items) ?? [];
  const counts = first?.roleCounts;

  // "Print": the rest of the list in batches the server allows (100), then print once it is on the page.
  const [printing, setPrinting] = useState(false);
  const printAll = async () => {
    if (!first) return;
    setPrinting(true);
    try {
      const want = Math.min(first.totalCount, PRINT_MAX_ROWS);
      if (items.length >= want) return;
      const all = [...items];
      while (all.length < want) {
        const page = await peopleApi.assignments(guid, { role, status, skip: all.length, take: 100 });
        if (page.items.length === 0) break;
        all.push(...page.items);
      }
      queryClient.setQueryData(queryKey, { pages: [{ ...first, items: all }], pageParams: [0] });
    } catch {
      setPrinting(false);
      toast.error("Couldn't load the list for printing.");
    }
  };
  useEffect(() => {
    if (!printing || list.isFetching || (list.hasNextPage && items.length < PRINT_MAX_ROWS)) return;
    setPrinting(false);
    // Outside the commit, so the light theme on `beforeprint` can render first; not cleared on the re-render.
    window.setTimeout(() => window.print(), 0);
  }, [printing, list.isFetching, list.hasNextPage, items.length]);

  return (
    <Surface
      title="Tasks"
      subtitle="Every role the person has on tasks. You see only tasks you may open."
      action={
        <Button
          className="no-print"
          size="small"
          color="inherit"
          startIcon={<PrintOutlinedIcon />}
          onClick={() => void printAll()}
          disabled={printing || !first || first.totalCount === 0}
        >
          {printing ? 'Preparing print…' : 'Print'}
        </Button>
      }
      padding={2.5}
    >
      <Stack spacing={2}>
        <SegmentedControl<PersonWorkStatus>
          label="Task state"
          value={status}
          onChange={setStatus}
          segments={[
            { value: 'Ongoing', label: 'Ongoing' },
            { value: 'InReview', label: 'In review' },
            { value: 'Overdue', label: 'Overdue' },
            { value: 'Completed', label: 'Completed' },
            { value: 'Canceled', label: 'Canceled' },
            { value: 'All', label: 'All' },
          ]}
        />
        <SegmentedControl<PersonRole | null>
          label="Role"
          value={role}
          onChange={setRole}
          segments={[
            { value: null, label: 'All roles' },
            ...roleOrder.map((r) => ({ value: r, label: roleLabels[r], count: counts?.[r] })),
          ]}
        />

        {list.isPending ? (
          <Skeleton variant="rounded" height={160} />
        ) : list.error ? (
          <Typography variant="body2" sx={{ color: (t) => t.app.data.danger }}>
            Couldn't load the tasks.
          </Typography>
        ) : items.length === 0 ? (
          <Typography variant="body2" sx={{
            color: 'text.secondary'
          }}>
            No tasks for this selection.
          </Typography>
        ) : (
          <>
          {first && (
            <Typography variant="body2" className="print-only">
              {items.length < first.totalCount
                ? `Printed ${items.length} of ${first.totalCount} tasks. The Print button prints the whole list.`
                : `${first.totalCount} ${plural(first.totalCount, ['task', 'tasks'])}`}
            </Typography>
          )}
          <Box component="ul" aria-label="The person's tasks" sx={{ m: 0, p: 0, listStyle: 'none', mx: -2.5, '& > li + li': { borderTop: 1, borderColor: 'divider' } }}>
            {items.map((a) => {
              const deadline = deadlineText(a.dateOfExpectedCompletion, a.state);
              return (
                <Box component="li" key={a.id} sx={{ breakInside: 'avoid' }}>
                  <ButtonBase
                    component={Link}
                    to={`/assignments/${a.id}`}
                    sx={{
                      width: '100%',
                      justifyContent: 'flex-start',
                      textAlign: 'left',
                      flexWrap: 'wrap',
                      columnGap: 2,
                      rowGap: 0.25,
                      px: 2.5,
                      py: 1.25,
                      borderRadius: 0,
                      '&:hover': { bgcolor: 'action.hover' },
                    }}
                  >
                    <Typography
                      variant="body2"
                      sx={{
                        color: 'text.secondary',
                        width: '6.5rem',
                        flexShrink: 0,
                        fontVariantNumeric: 'tabular-nums'
                      }}>
                      {formatAssignmentCode(a.code)}
                    </Typography>
                    <Box sx={{ flex: '1 1 12rem', minWidth: 0 }}>
                      <Typography variant="body2" sx={{ overflowWrap: 'break-word' }}>
                        {a.name}
                      </Typography>
                      <Typography variant="caption" sx={{
                        color: 'text.secondary'
                      }}>
                        {a.roles.map((r) => roleLabels[r]).join(', ')}
                        {' · '}
                        {assignmentStateLabel(a)}
                      </Typography>
                    </Box>
                    <Typography
                      variant="body2"
                      sx={{ color: (t) => deadlineColor(deadline, t, t.palette.text.secondary), fontVariantNumeric: 'tabular-nums' }}
                    >
                      {deadline.text}
                    </Typography>
                  </ButtonBase>
                </Box>
              );
            })}
          </Box>
          </>
        )}

        {list.hasNextPage && (
          <Box className="no-print">
            <Button size="small" color="inherit" disabled={list.isFetchingNextPage} onClick={() => void list.fetchNextPage()}>
              Show more
            </Button>
          </Box>
        )}
      </Stack>
    </Surface>
  );
}

/**
 * A person's page: their load, how they deliver, and every assignment they are part of. Reached by
 * the person themselves and by the admins of their department; the server decides what is shown.
 */
export function PersonPage() {
  const { guid = '' } = useParams();
  const navigate = useNavigate();
  const { year } = useSelectedYear();
  const [periodKey, setPeriodKey] = useState('12');
  const period = periods.find((p) => p.key === periodKey)!;

  const overview = useQuery({
    queryKey: ['people', guid, 'overview', period.value],
    queryFn: () => peopleApi.overview(guid, period.value),
    // Another period of the same person keeps the figures up while it loads, so they change in
    // place instead of blinking to a skeleton. Another person starts clean.
    placeholderData: (previous, previousQuery) => (previousQuery?.queryKey[1] === guid ? previous : undefined),
    retry: (count, error) => !(error instanceof ApiError && error.status < 500) && count < 2,
  });

  useDocumentTitle(overview.data ? overview.data.person.name : 'Person');

  const back = (
    <Button className="no-print" size="small" color="inherit" startIcon={<ArrowBackRoundedIcon />} onClick={() => void navigate(-1)} sx={{ color: 'text.secondary', ml: -1, mb: 1 }}>
      Back
    </Button>
  );

  if (overview.error instanceof ApiError && overview.error.status === 403) {
    return (
      <Unavailable
        icon={BlockRoundedIcon}
        title="You don't have access here"
        message="A person's page is seen by them and by their department's admins."
        action={
          <Button component={Link} to="/" variant="contained">
            Go to the home page
          </Button>
        }
      />
    );
  }
  if (overview.error instanceof ApiError && overview.error.status === 404) {
    return <Unavailable icon={SearchOffRoundedIcon} title="Person not found" message="This person isn't in the app yet." />;
  }

  const data = overview.data;
  const stats = data?.stats;
  let tiles: ReactNode = <Skeleton variant="rounded" height={96} />;
  if (data && stats) {
    tiles = (
      <Surface>
        <Box sx={{ display: 'grid', gap: 2.5, gridTemplateColumns: 'repeat(auto-fit, minmax(10rem, 1fr))' }}>
          <StatTile label="Ongoing" value={stats.ongoing} tone="info" footnote="where responsible" />
          <StatTile label="Overdue" value={stats.overdue} tone="danger" alert={stats.overdue > 0} />
          <StatTile label="Within 7 days" value={stats.dueSoon} />
          <StatTile label="In review" value={stats.inReview} tone="review" />
          <StatTile label="Issued, ongoing" value={data.givenOutOngoing} footnote="they issued" />
        </Box>
      </Surface>
    );
  }

  return (
    <Box sx={{ maxWidth: 1240, mx: 'auto' }}>
      {back}
      <PageHeader
        title={data?.person.name ?? 'Person'}
        // The mail is a mailto: link.
        subtitle={
          data && (data.person.departmentCode || data.person.mail) ? (
            <>
              {data.person.departmentCode && `Department ${data.person.departmentCode}`}
              {data.person.departmentCode && data.person.mail && ' · '}
              {data.person.mail && (
                <MuiLink href={`mailto:${data.person.mail}`} color="inherit" underline="hover">
                  {data.person.mail}
                </MuiLink>
              )}
            </>
          ) : undefined
        }
        actions={
          <SegmentedControl
            label="Period"
            value={periodKey}
            onChange={setPeriodKey}
            segments={periods.map((p) => ({ value: p.key, label: p.label }))}
          />
        }
      />
      <Stack spacing={4}>
        {tiles}

        {data && stats && (
          <Surface title="Progress" subtitle="Tasks the person is responsible for, completed in the chosen period.">
            <Box sx={{ display: 'grid', gap: 2.5, gridTemplateColumns: 'repeat(auto-fit, minmax(10rem, 1fr))' }}>
              <StatTile label="Completed" value={stats.closed} tone="done" />
              <StatTile label="On time" value={percent(stats.onTimeRate)} footnote="finished by the deadline" />
              <StatTile label="Time to complete" value={days(stats.medianDaysToClose)} footnote="median from start" />
            </Box>
          </Surface>
        )}

        {data && <ActivitySection guid={guid} year={year} title="Activity" />}

        {data && <Comparison overview={data} />}

        {data && <DepartmentMembership guid={guid} name={data.person.name} departmentId={data.person.departmentId} />}

        {data && <Teams guid={guid} />}

        <AssignmentList guid={guid} />
      </Stack>
    </Box>
  );
}
