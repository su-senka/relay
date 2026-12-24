import { useState, type ReactNode } from 'react';
import { Link } from 'react-router';
import { Box, Button, Skeleton, Stack, Typography, type Theme } from '@mui/material';
import { useQuery } from '@tanstack/react-query';
import { myWorkApi } from '../api/clients/myWork';
import {
  AssignmentParticipation,
  AssignmentState,
  AssignmentStateFilter,
  type MyWorkActivity,
  type MyWorkBlock,
  type MyWorkRecent,
  type MyWorkTask,
} from '../api/contracts';
import { ActivitySection } from '../components/ActivitySection';
import { CardStack } from '../components/CardStack';
import { EmptyState } from '../components/EmptyState';
import { PageHeader } from '../components/PageHeader';
import { QueryStateGate } from '../components/QueryStateGate';
import { ScrollFeed } from '../components/ScrollFeed';
import { SegmentedControl } from '../components/SegmentedControl';
import { StatusDot } from '../components/StatusDot';
import { Surface } from '../components/Surface';
import { useSelectedYear } from '../context/year';
import { useUser } from '../auth/useUser';
import { deadlineText, markTone } from '../lib/deadline';
import { assignmentStateLabel, formatAssignmentCode, formatRelativeTime } from '../lib/format';
import { fallbackHistoryKind, historyKinds } from '../lib/historyLabels';

/** How far back "Activity" looks; the server's GetMyWorkHandler.ActivityDays. */
const ACTIVITY_DAYS = 14;

/** Personal view with the same picks as "My work in progress": Solver or Coworker, Ongoing or Overdue. */
const inProgressHref = `/personal?sel=${[AssignmentParticipation.Responsible, AssignmentParticipation.Coworking]
  .flatMap((role) => [AssignmentStateFilter.Ongoing, AssignmentStateFilter.Overdue].map((state) => `${role}:${state}`))
  .join(',')}`;

/**
 * The board's cards share one height per row and their rows scroll inside them (a `ScrollFeed`),
 * so the page is a screen of cards, not one long column. The columns follow the board's own width
 * (container queries), not the window's, since the sidebar takes part of it: one column on a
 * phone, two on a tablet or a narrow window, three on a wide one. Widths in rem, so larger text
 * gets fewer columns.
 */
// Two rows of cards fill the window under the page title (about 17rem: the bar, the title, the
// gaps), so the board is one screen; never shorter than 18rem nor taller than 26rem.
const WIDGET = 'clamp(18rem, calc((100dvh - 17rem) / 2), 26rem)';
/** The box the board measures (a container query cannot ask the grid about itself). */
const boardContainer = { containerType: 'inline-size', containerName: 'relay-board' } as const;
const boardSx = {
  display: 'grid',
  gap: 2.5,
  gridTemplateColumns: 'minmax(0, 1fr)',
  gridTemplateAreas: '"work" "wait" "recent" "activity" "pins"',
  // One column: each card is at most this tall, shorter when it holds less.
  '& > *': { minWidth: 0, maxHeight: '26rem' },
  '@container relay-board (min-width: 44rem)': {
    gridTemplateColumns: 'minmax(0, 7fr) minmax(0, 5fr)',
    gridTemplateAreas: '"work wait" "recent activity" "pins pins"',
    gridTemplateRows: `${WIDGET} ${WIDGET} auto`,
    '& > *': { maxHeight: WIDGET },
  },
  '@container relay-board (min-width: 68rem)': {
    gridTemplateColumns: 'repeat(3, minmax(0, 1fr))',
    gridTemplateAreas: '"work work wait" "recent activity pins"',
    gridTemplateRows: `${WIDGET} ${WIDGET}`,
  },
} as const;

/**
 * My work: the person's own page, where everyone but admins lands.
 * Five cards for the chosen year: what I am working on, what waits for my approval, what I
 * opened or changed lately, what others did on my tasks, and my pins.
 */
export function MyWorkPage() {
  const { year } = useSelectedYear();
  const { data: user } = useUser();
  const work = useQuery({ queryKey: ['my-work', year], queryFn: () => myWorkApi.get(year) });
  const [recent, setRecent] = useState<'viewed' | 'changed'>('viewed');

  return (
    <Box sx={{ maxWidth: 1240, mx: 'auto' }}>
      <PageHeader title="My work" subtitle={`${year}`} />
      <QueryStateGate isPending={work.isPending} error={work.error} fallback={<Placeholder />}>
        {work.data && (
          <Box sx={boardContainer}>
            <Box sx={boardSx}>
              <TaskBlock
                area="work"
                title="My work in progress"
                subtitle="You solve or work on · by deadline"
                block={work.data.inProgress}
                empty="Nothing in progress. Tasks you solve or work on will show here."
                action={
                  <Button size="small" component={Link} to={inProgressHref}>
                    Show all
                  </Button>
                }
              />
              <TaskBlock
                area="wait"
                title="Waiting for me"
                subtitle="Sent to you for review"
                block={work.data.awaitingMe}
                empty="Nothing is waiting for your review."
              />
              <Widget
                area="recent"
                title="Recent"
                action={
                  <SegmentedControl
                    label="Recent"
                    value={recent}
                    onChange={setRecent}
                    segments={[
                      { value: 'viewed', label: 'Viewed' },
                      { value: 'changed', label: 'Edited by me' },
                    ]}
                  />
                }
              >
                {recent === 'viewed' ? (
                  <RecentList
                    label="Viewed"
                    items={work.data.viewed}
                    verb="opened"
                    empty="You haven't opened a task this year yet."
                  />
                ) : (
                  <RecentList
                    label="Edited by me"
                    items={work.data.changedByMe}
                    verb="edited"
                    empty="You haven't edited anything this year yet."
                  />
                )}
              </Widget>
              <Widget
                area="activity"
                title="Activity"
                subtitle={`What others did on your tasks in ${ACTIVITY_DAYS} days`}
              >
                {work.data.activity.length ? (
                  <ScrollFeed label="Activity" fill sx={feedSx}>
                    {work.data.activity.map((a) => (
                      <ActivityRow key={`${a.task.id}-${a.atUtc}-${a.actor.guid}`} activity={a} />
                    ))}
                  </ScrollFeed>
                ) : (
                  <Empty message="Nobody else changed anything on your tasks." />
                )}
              </Widget>
              <Widget area="pins" title="Pinned">
                {work.data.pinned.length ? (
                  // The stack moves its own cards, so the feed only scrolls it.
                  <ScrollFeed label="Pinned tasks" component="div" fill sx={{ px: 2.5, pt: 0.5, pb: 2.5 }}>
                    <CardStack label="Pinned">
                      {work.data.pinned.map((t) => (
                        <TaskRow key={t.id} task={t} component="div" />
                      ))}
                    </CardStack>
                  </ScrollFeed>
                ) : (
                  <Empty message="Nothing pinned. Pin a task on its detail page." />
                )}
              </Widget>
            </Box>
          </Box>
        )}
      </QueryStateGate>
      {user?.id && (
        <Box sx={{ mt: 4 }}>
          <ActivitySection guid={user.id} year={year} title="My activity" />
        </Box>
      )}
    </Box>
  );
}

function Placeholder() {
  return (
    <Box sx={boardContainer}>
      <Box sx={boardSx}>
        {['work', 'wait', 'recent', 'activity', 'pins'].map((area) => (
          <Skeleton
            key={area}
            variant="rounded"
            sx={{
              gridArea: area,
              height: '100%',
              minHeight: '12rem',
              borderRadius: (t) => `${t.app.radius.card}px`,
            }}
          />
        ))}
      </Box>
    </Box>
  );
}

/** The rows of a card run edge to edge, under the title's 20px inset. */
const feedSx = { pb: 1 } as const;

/** One card of the board: a `Surface` whose rows scroll inside it. */
function Widget({
  area,
  title,
  subtitle,
  action,
  children,
}: {
  area: string;
  title: string;
  subtitle?: string;
  action?: ReactNode;
  children: ReactNode;
}) {
  return (
    <Surface title={title} subtitle={subtitle} action={action} flush scroll sx={{ gridArea: area }}>
      {children}
    </Surface>
  );
}

/** An empty card says so in the middle of the space it has, not in a line at its top. */
function Empty({ message }: { message: string }) {
  return (
    <Stack
      sx={{
        alignItems: 'center',
        justifyContent: 'center',
        flex: 1,
        px: 2.5,
        pb: 2.5,
        textAlign: 'center'
      }}>
      <EmptyState compact message={message} />
    </Stack>
  );
}

/** A block of tasks: the first ten, earliest deadline first, and how many there are in all. */
function TaskBlock({
  area,
  title,
  subtitle,
  block,
  empty,
  action,
}: {
  area: string;
  title: string;
  subtitle: string;
  block: MyWorkBlock;
  empty: string;
  action?: ReactNode;
}) {
  const more = block.total > block.items.length;
  return (
    <Widget
      area={area}
      title={block.total ? `${title} (${block.total})` : title}
      subtitle={subtitle}
      action={block.total ? action : undefined}
    >
      {block.items.length ? (
        <ScrollFeed label={title} fill sx={feedSx}>
          {block.items.map((t) => (
            <TaskRow key={t.id} task={t} />
          ))}
          {more && (
            <Box component="li" sx={{ px: 2.5, py: 1 }}>
              <Typography variant="caption" sx={{
                color: 'text.secondary'
              }}>
                {`The first ${block.items.length} of ${block.total}, by deadline.`}
              </Typography>
            </Box>
          )}
        </ScrollFeed>
      ) : (
        <Empty message={empty} />
      )}
    </Widget>
  );
}

function RecentList({
  label,
  items,
  verb,
  empty,
}: {
  label: string;
  items: MyWorkRecent[];
  verb: string;
  empty: string;
}) {
  if (!items.length) return <Empty message={empty} />;
  return (
    <ScrollFeed label={label} fill sx={feedSx}>
      {items.map((r) => (
        <TaskRow key={r.task.id} task={r.task} after={`${verb} ${formatRelativeTime(r.atUtc)}`} />
      ))}
    </ScrollFeed>
  );
}

/**
 * A row is the whole of its task: the name is the link, stretched over the row (the card-link
 * pattern), so a tap anywhere on the row opens it. On a phone only the name's line was a target,
 * 16px tall. The row is tinted on hover and outlined while its link has keyboard focus.
 */
const rowSx = {
  position: 'relative',
  display: 'flex',
  gap: 1,
  minWidth: 0,
  px: 2.5,
  py: 1,
  transition: (t: Theme) => `background-color .16s ${t.app.easing}`,
  '&:hover': { bgcolor: 'action.hover' },
  '&:has(a:focus-visible)': { outline: (t: Theme) => `2px solid ${t.app.data.focus}`, outlineOffset: -2 },
  '@media (pointer: coarse)': { minHeight: 44 },
} as const;

/** The task's name as a link, under it its number and where it stands: the deadline while open, else the state. A card in a `CardStack` is a `div`: the stack gives the `li`, and its own padding. */
function TaskRow({
  task,
  after,
  component = 'li',
}: {
  task: MyWorkTask;
  after?: string;
  component?: 'li' | 'div';
}) {
  const deadline = deadlineText(task.dateOfExpectedCompletion, task.state);
  const status = task.state === AssignmentState.Ongoing ? deadline.text : assignmentStateLabel(task);
  return (
    <Stack
      component={component}
      direction="row"
      spacing={1}
      sx={component === 'li' ? rowSx : { minWidth: 0 }}
    >
      <Box aria-hidden sx={{ pt: '0.4rem', display: 'flex', flexShrink: 0 }}>
        <StatusDot tone={markTone(task.state, deadline)} />
      </Box>
      <Box sx={{ minWidth: 0 }}>
        <TaskName task={task} />
        <Typography
          variant="caption"
          component="div"
          sx={{
            color: 'text.secondary',
            fontVariantNumeric: 'tabular-nums'
          }}>
          {[formatAssignmentCode(task.code), status, after].filter(Boolean).join(' · ')}
        </Typography>
      </Box>
    </Stack>
  );
}

function TaskName({ task }: { task: MyWorkTask }) {
  return (
    <Typography
      component={Link}
      to={`/assignments/${task.id}`}
      variant="body2"
      sx={{
        color: 'text.primary',
        fontWeight: 500,
        textDecoration: 'none',
        overflowWrap: 'anywhere',
        // Stretched over the row (or the stack's card), which shows the focus instead.
        '&::after': { content: '""', position: 'absolute', inset: 0 },
        '&:focus-visible': { outline: 'none' },
      }}
    >
      {task.name}
    </Typography>
  );
}

/** What someone did, in history's words: "Name changed, dates changed"; a comment says "Comment". */
function activityWhat(a: MyWorkActivity): string {
  if (a.comment !== null) return 'Comment';
  return a.kinds
    .map((k, i) => {
      const label = (historyKinds[k] ?? fallbackHistoryKind).label;
      return i ? label.charAt(0).toLowerCase() + label.slice(1) : label;
    })
    .join(', ');
}

function ActivityRow({ activity: a }: { activity: MyWorkActivity }) {
  const { Icon } = a.comment !== null ? historyKinds.NoteAdded : (historyKinds[a.kinds[0]] ?? fallbackHistoryKind);
  return (
    <Stack component="li" direction="row" spacing={1.25} sx={rowSx}>
      <Icon aria-hidden sx={{ fontSize: '1.125rem', color: 'text.secondary', mt: '0.125rem', flexShrink: 0 }} />
      <Box sx={{ minWidth: 0 }}>
        <TaskName task={a.task} />
        <Typography variant="caption" component="div" sx={{
          color: 'text.secondary'
        }}>
          {`${a.actor.displayName} · ${activityWhat(a)} · ${formatRelativeTime(a.atUtc)}`}
        </Typography>
        {a.comment && (
          <Typography
            variant="body2"
            sx={{
              color: 'text.secondary',
              mt: 0.5,
              overflowWrap: 'anywhere'
            }}>
            {`"${a.comment}"`}
          </Typography>
        )}
      </Box>
    </Stack>
  );
}
