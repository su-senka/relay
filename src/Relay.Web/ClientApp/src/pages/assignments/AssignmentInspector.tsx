import { Fragment, lazy, Suspense, type ReactNode } from 'react';
import { Link } from 'react-router';
import AccountTreeOutlinedIcon from '@mui/icons-material/AccountTreeOutlined';
import AddRoundedIcon from '@mui/icons-material/AddRounded';
import CloseRoundedIcon from '@mui/icons-material/CloseRounded';
import LockOutlinedIcon from '@mui/icons-material/LockOutlined';
import ViewSidebarOutlinedIcon from '@mui/icons-material/ViewSidebarOutlined';
import { Box, Button, ButtonBase, Chip, Divider, IconButton, Skeleton, Stack, Tooltip, Typography } from '@mui/material';
import { useQuery } from '@tanstack/react-query';
import { assignmentsApi } from '../../api/clients/assignments';
import type { AssignmentDetail, PersonRef } from '../../api/contracts';
import { LinkList } from '../../components/AssignmentLinks';
import { RouteFallback } from '../../components/RouteFallback';
import { PersonHover } from '../../components/PersonHover';
import { PinToggle } from '../../components/PinToggle';
import { StatusDot } from '../../components/StatusDot';
import { deadlineColor, deadlineText, markTone } from '../../lib/deadline';
import { assignmentStateLabel, formatAssignmentCode, formatDate } from '../../lib/format';
import { DepartmentSections } from '../../components/DepartmentSections';
import { RichHtml } from '../../components/RichHtml';
import { useAssignmentLinks } from '../../hooks/useAssignmentLinks';
import { useViewportFill } from '../../hooks/useViewportFill';
import { canCreateSubtask, hierarchyPath, newSubtaskPath } from '../../lib/assignmentActions';

// Loaded on demand: it carries the rich-text editor, which the list page itself does not need (PERF-09).
const CommentsSection = lazy(() => import('../../components/CommentsSection').then((m) => ({ default: m.CommentsSection })));

/** Each name on its own with a hover card, comma-separated. */
function Names({ people }: { people: PersonRef[] }) {
  if (people.length === 0) return <>–</>;
  return (
    <>
      {people.map((p, i) => (
        <Fragment key={p.guid}>
          {i > 0 && ', '}
          <PersonHover guid={p.guid} displayName={p.displayName}>
            {p.displayName}
          </PersonHover>
        </Fragment>
      ))}
    </>
  );
}

function Fact({ label, children }: { label: string; children: ReactNode }) {
  return (
    <Box component="div" sx={{ display: 'grid', gridTemplateColumns: '6.5rem minmax(0, 1fr)', gap: 1.5, py: 0.5 }}>
      <Typography variant="body2" component="dt" sx={{
        color: 'text.secondary'
      }}>
        {label}
      </Typography>
      <Typography variant="body2" component="dd" sx={{ m: 0, overflowWrap: 'anywhere' }}>
        {children}
      </Typography>
    </Box>
  );
}

function Section({ title, children }: { title: string; children: ReactNode }) {
  return (
    <Box component="section" sx={{ px: 2.5, py: 2 }}>
      <Typography variant="subtitle2" component="h3" sx={{ mb: 1 }}>
        {title}
      </Typography>
      {children}
    </Box>
  );
}

/**
 * The list's detail panel: what the assignment is, its state and deadline, who is on it, the
 * description, its sub-assignments and the conversation. Everything else (attachments, history,
 * review, lock, transfer) is one click away in "Detail". Reads the same queries as the
 * detail page, so opening the full page after the inspector is instant.
 */
export function AssignmentInspector({
  id,
  isPinned,
  onTogglePin,
  onInspect,
  onClose,
  dock,
  floating = false,
}: {
  id: number;
  isPinned: boolean;
  onTogglePin: () => void;
  onInspect: (id: number) => void;
  onClose: () => void;
  /** Present where a permanent pane fits: lets the reader dock the inspector or float it again. */
  dock?: { docked: boolean; onChange: (docked: boolean) => void };
  /** Floats over the list instead of sitting beside it: lifted with a stronger shadow. */
  floating?: boolean;
}) {
  const detail = useQuery({ queryKey: ['assignments', 'detail', id], queryFn: () => assignmentsApi.detail(id) });
  const children = useQuery({
    queryKey: ['assignments', 'subordinates', id],
    queryFn: () => assignmentsApi.subordinates(id),
    staleTime: 30_000,
  });

  const a = detail.data;
  // Docked, it ends where the list card ends: at the bottom of the window.
  const fill = useViewportFill<HTMLElement>(!floating);

  return (
    <Box
      ref={fill.ref}
      component="aside"
      role="region"
      aria-label="Task preview"
      aria-busy={detail.isPending}
      sx={{
        position: 'sticky',
        top: 80,
        maxHeight: fill.room !== null ? `${fill.room}px` : 'calc(100vh - 104px)',
        overflowY: 'auto',
        overscrollBehavior: 'contain',
        bgcolor: 'background.paper',
        border: 1,
        borderColor: 'divider',
        borderRadius: (t) => `${t.app.radius.card}px`,
        boxShadow: (t) => (floating ? t.app.elevation.overlay : t.app.elevation.resting),
      }}
    >
      <Box
        sx={{
          position: 'sticky',
          top: 0,
          zIndex: 1,
          bgcolor: 'background.paper',
          px: 2.5,
          pt: 2,
          pb: 1.5,
          borderBottom: 1,
          borderColor: 'divider',
        }}
      >
        <Stack direction="row" spacing={1} sx={{
          alignItems: 'flex-start'
        }}>
          <Box sx={{ flexGrow: 1, minWidth: 0 }}>
            <Typography
              variant="caption"
              sx={{
                color: 'text.secondary',
                display: 'flex',
                alignItems: 'center',
                gap: 0.5
              }}>
              {a ? formatAssignmentCode(a.code) : <Skeleton width={80} />}
              {a?.isLocked && <LockOutlinedIcon titleAccess="Locked" sx={{ fontSize: 14 }} />}
            </Typography>
            <Typography variant="h5" component="h2" sx={{ overflowWrap: 'anywhere' }}>
              {a ? a.name : <Skeleton width="80%" />}
            </Typography>
          </Box>
          <Tooltip title="Close preview">
            <IconButton size="small" aria-label="Close preview" onClick={onClose} sx={{ mt: -0.5, mr: -1 }}>
              <CloseRoundedIcon fontSize="small" />
            </IconButton>
          </Tooltip>
        </Stack>
        <Stack
          direction="row"
          spacing={1}
          sx={{
            alignItems: 'center',
            mt: 1.5
          }}>
          <Button size="small" component={Link} to={`/assignments/${id}`} sx={{ bgcolor: 'action.hover', color: 'text.primary', px: 1.5 }}>
            Detail
          </Button>
          <PinToggle pinned={isPinned} onToggle={onTogglePin} />
          <Tooltip title="Task hierarchy">
            <IconButton size="small" component={Link} to={hierarchyPath(id)} aria-label="Task hierarchy">
              <AccountTreeOutlinedIcon fontSize="small" />
            </IconButton>
          </Tooltip>
          {a && canCreateSubtask(a) && (
            <Tooltip title="Create sub-task">
              <IconButton size="small" component={Link} to={newSubtaskPath(id)} aria-label="Create sub-task">
                <AddRoundedIcon fontSize="small" />
              </IconButton>
            </Tooltip>
          )}
          {dock && (
            <Box sx={{ ml: 'auto !important' }}>
              <Tooltip title={dock.docked ? 'Undock panel' : 'Dock panel'}>
                <IconButton
                  size="small"
                  aria-label={dock.docked ? 'Undock panel' : 'Dock panel'}
                  aria-pressed={dock.docked}
                  onClick={() => dock.onChange(!dock.docked)}
                  sx={dock.docked ? { color: 'primary.main' } : undefined}
                >
                  <ViewSidebarOutlinedIcon fontSize="small" />
                </IconButton>
              </Tooltip>
            </Box>
          )}
        </Stack>
      </Box>

      {detail.isPending ? (
        <Stack spacing={1} sx={{ p: 2.5 }} aria-hidden>
          {Array.from({ length: 6 }, (_, i) => (
            <Skeleton key={i} variant="text" width={`${55 + ((i * 13) % 40)}%`} />
          ))}
        </Stack>
      ) : detail.error || !a ? (
        <Typography
          variant="body2"
          sx={{
            color: 'text.secondary',
            p: 2.5
          }}>
          Couldn't load the task.
        </Typography>
      ) : (
        <InspectorBody assignment={a} subtasks={children.data ?? []} onInspect={onInspect} />
      )}
    </Box>
  );
}

/**
 * Where a floating inspector lives: fixed to the right edge under the app bar, so the list keeps its
 * width and position. Mounted once per open (the panel inside is keyed per assignment), so the short
 * entrance plays on opening and not on every ↑↓. Docked, it is just the grid cell.
 */
export function InspectorSlot({ floating, children }: { floating: boolean; children: ReactNode }) {
  if (!floating) return <>{children}</>;
  return (
    <Box
      sx={{
        position: 'fixed',
        top: 80,
        right: 16,
        width: 420,
        maxWidth: 'calc(100vw - 32px)',
        zIndex: (t) => t.zIndex.appBar - 1,
        animation: 'inspector-in 140ms ease-out',
        '@keyframes inspector-in': { from: { opacity: 0, transform: 'translateX(12px)' }, to: { opacity: 1, transform: 'none' } },
        '@media (prefers-reduced-motion: reduce)': { animation: 'none' },
      }}
    >
      {children}
    </Box>
  );
}

/** The docked pane before anything is picked: says how to fill it, and lets the reader take the space back. */
export function InspectorPlaceholder({ onUndock }: { onUndock: () => void }) {
  return (
    <Box
      component="aside"
      role="region"
      aria-label="Task preview"
      sx={{
        position: 'sticky',
        top: 80,
        minHeight: 240,
        display: 'flex',
        flexDirection: 'column',
        alignItems: 'center',
        justifyContent: 'center',
        gap: 1.5,
        px: 3,
        textAlign: 'center',
        border: 1,
        borderStyle: 'dashed',
        borderColor: 'divider',
        borderRadius: (t) => `${t.app.radius.card}px`,
      }}
    >
      <Typography variant="body2" sx={{
        color: 'text.secondary'
      }}>
        Pick a task in the list. ↑↓ move through tasks, Esc closes the preview.
      </Typography>
      <Button size="small" onClick={onUndock} sx={{ bgcolor: 'action.hover', color: 'text.primary', px: 1.5 }}>
        Undock panel
      </Button>
    </Box>
  );
}

function InspectorBody({
  assignment: a,
  subtasks,
  onInspect,
}: {
  assignment: AssignmentDetail;
  subtasks: { id: number; code: string; name: string; state: AssignmentDetail['state']; dateOfExpectedCompletion: string | null }[];
  onInspect: (id: number) => void;
}) {
  const deadline = deadlineText(a.dateOfExpectedCompletion, a.state);

  return (
    <>
      <Box component="dl" sx={{ m: 0, px: 2.5, py: 1.5 }}>
        <Fact label="State">
          <Box component="span" sx={{ display: 'inline-flex', alignItems: 'center', gap: 0.75 }}>
            <StatusDot tone={markTone(a.state, deadline)} />
            {deadline.overdue ? 'Overdue' : assignmentStateLabel(a)} · {a.percentFinished} % done
          </Box>
        </Fact>
        {/* Started before Deadline, as on the detail page. */}
        <Fact label="Started">{formatDate(a.dateStarted)}</Fact>
        <Fact label="Deadline">
          {/* The full date always; the words ("in 3 days", "5 days overdue") only when they add something. */}
          {formatDate(a.dateOfExpectedCompletion)}
          {/\p{L}/u.test(deadline.text) && (
            <Box component="span" sx={{ color: (t) => deadlineColor(deadline, t, t.palette.text.secondary) }}>
              {' · '}
              {deadline.text}
            </Box>
          )}
        </Fact>
        <Fact label="Solver"><Names people={a.solverList} /></Fact>
        {a.coworkers.length > 0 && <Fact label="Coworker"><Names people={a.coworkers} /></Fact>}
        {a.parentId !== null && <Fact label="Responsible">{a.owner ? <Names people={[a.owner]} /> : '–'}</Fact>}
        {a.position && (
          <Fact label="Responsible">
            {a.position.abbreviation} — {a.position.positionName}
            {a.position.manager && (
              <>
                {' ('}
                <Names people={[a.position.manager]} />
                {')'}
              </>
            )}
          </Fact>
        )}
        <Fact label="Category">{a.category?.name ?? '–'}</Fact>
        <Fact label="Department: sections">
          <DepartmentSections a={a} />
        </Fact>
        {a.tags.length > 0 && (
          <Fact label="Tags">
            <Box component="span" sx={{ display: 'inline-flex', flexWrap: 'wrap', gap: 0.5 }}>
              {a.tags.map((tag) => (
                <Chip key={tag.id} size="small" label={tag.name} />
              ))}
            </Box>
          </Fact>
        )}
      </Box>

      <Divider />
      <Section title="Description">
        {a.description ? (
          <RichHtml html={a.description} gap="0.5em" sx={{ typography: 'body2' }} />
        ) : (
          <Typography variant="body2" sx={{
            color: 'text.secondary'
          }}>
            Bez popisu.
          </Typography>
        )}
      </Section>

      {subtasks.length > 0 && (
        <>
          <Divider />
          <Section title={`Sub-tasks (${subtasks.length})`}>
            <Stack component="ul" sx={{ listStyle: 'none', m: 0, p: 0 }}>
              {subtasks.map((s) => {
                const d = deadlineText(s.dateOfExpectedCompletion, s.state);
                return (
                  <li key={s.id}>
                    <ButtonBase
                      onClick={() => onInspect(s.id)}
                      sx={{
                        width: 'calc(100% + 16px)',
                        mx: -1,
                        px: 1,
                        py: 0.75,
                        justifyContent: 'flex-start',
                        textAlign: 'left',
                        gap: 1,
                        borderRadius: (t) => `${t.app.radius.control}px`,
                        '&:hover': { bgcolor: 'action.hover' },
                      }}
                    >
                      <StatusDot tone={markTone(s.state, d)} />
                      <Typography variant="body2" sx={{ flexGrow: 1, minWidth: 0 }}>
                        {s.name}
                        <Box component="span" sx={{ color: 'text.secondary' }}> · {formatAssignmentCode(s.code)}</Box>
                      </Typography>
                    </ButtonBase>
                  </li>
                );
              })}
            </Stack>
          </Section>
        </>
      )}

      <InspectorLinks assignment={a} />

      <Divider />
      <Box sx={{ px: 2.5, py: 2 }}>
        <Suspense fallback={<RouteFallback />}>
          <CommentsSection assignmentId={a.id} plain />
        </Suspense>
      </Box>
    </>
  );
}

/** "Related tasks", to read: changes are made on the detail page. */
function InspectorLinks({ assignment: a }: { assignment: AssignmentDetail }) {
  const links = useAssignmentLinks(a.id);
  if (!links.data?.length) return null;
  return (
    <>
      <Divider />
      <Section title={`Related tasks (${links.data.length})`}>
        <LinkList links={links.data} from={a} />
      </Section>
    </>
  );
}
