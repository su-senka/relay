import { LONG_LIST_AFTER } from '../lib/longList';
import { useEffect, useRef, useState } from 'react';
import { Link, useLocation, useNavigate, useParams } from 'react-router';
import AccountTreeOutlinedIcon from '@mui/icons-material/AccountTreeOutlined';
import AddIcon from '@mui/icons-material/Add';
import ArrowBackRoundedIcon from '@mui/icons-material/ArrowBackRounded';
import ContentCopyRounded from '@mui/icons-material/ContentCopyRounded';
import LinkOffRoundedIcon from '@mui/icons-material/LinkOffRounded';
import DriveFileMoveOutlinedIcon from '@mui/icons-material/DriveFileMoveOutlined';
import EditOutlinedIcon from '@mui/icons-material/EditOutlined';
import LinkRoundedIcon from '@mui/icons-material/LinkRounded';
import LockOpenOutlinedIcon from '@mui/icons-material/LockOpenOutlined';
import LockOutlinedIcon from '@mui/icons-material/LockOutlined';
import MoreHorizRoundedIcon from '@mui/icons-material/MoreHorizRounded';
import PrintOutlinedIcon from '@mui/icons-material/PrintOutlined';
import {
  Box,
  Button,
  Chip,
  Divider,
  IconButton,
  ListItemIcon,
  Menu,
  MenuItem,
  Stack,
  Tooltip,
  Typography,
} from '@mui/material';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { assignmentsApi } from '../api/clients/assignments';
import { ReviewAction, type AssignmentDetail, type PersonRef } from '../api/contracts';
import { ApiError } from '../api/http';
import { AttachmentsSection } from '../components/AttachmentsSection';
import type { CreatedState } from './AssignmentCreatePage';
import { ChangeHistory } from '../components/ChangeHistory';
import { CommentsSection } from '../components/CommentsSection';
import { EmptyState } from '../components/EmptyState';
import { quiet } from './assignment-detail/quiet';
import { RelatedSection } from './assignment-detail/RelatedSection';
import { DetailFacts } from './assignment-detail/DetailFacts';
import { DetailPeople } from './assignment-detail/DetailPeople';
import { useInlineEdit, useResponsibleEditable } from './assignment-detail/inlineEdit';
import { DescriptionBody, TitleEditor } from './assignment-detail/TextEditors';
import { LockDialog } from '../components/LockDialog';
import { NotificationSettingsButton } from '../components/NotificationSettingsButton';
import { PinToggle } from '../components/PinToggle';
import { QueryStateGate } from '../components/QueryStateGate';
import { StatusDot } from '../components/StatusDot';
import { Unavailable } from '../components/Unavailable';
import { Surface } from '../components/Surface';
import { useToast } from '../context/toast';
import { reviewErrorMessage } from '../lib/review';
import { useChosenDepartment } from '../context/department';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { deadlineColor, deadlineText, markTone } from '../lib/deadline';
import { assignmentStateLabel, formatAssignmentCode, formatDate } from '../lib/format';
import { plural } from '../lib/plural';
import type { TransferPick } from '../lib/transfer';
import { canCreateSubtask, hierarchyPath, newSubtaskPath } from '../lib/assignmentActions';
import { PAGE_WIDTH } from './assignment-form/AssignmentForm';
import { AssignmentTable, type TableActions } from './assignments/AssignmentTable';
import { usePins } from './assignments/useListPage';
import { TransferSubtasksDialog } from './assignments/TransferSubtasksDialog';
import { useTransfer } from './assignments/useTransfer';


const UNAVAILABLE = 'Task not available';

/**
 * One assignment. A page header (number and where it lives, the name, one status line), the
 * content on the left (description, sub-assignments, attachments, comments, history) and the
 * facts and people on the right. Whoever may edit it edits each value where it stands; the one primary action is the review step when there is one. Everything
 * occasional sits in the ⋯ menu instead of a row of unlabelled icons.
 */
export function AssignmentDetailPage() {
  const { id } = useParams();
  const assignmentId = Number(id);
  const navigate = useNavigate();
  const location = useLocation();
  const { data: department } = useChosenDepartment();
  const queryClient = useQueryClient();
  const toast = useToast();
  const pins = usePins();

  // Attachments the create form could not upload: Attachments names them once. The history entry
  // forgets them, so a reload does not say it again.
  const [createdFailures] = useState(() => ({
    id: assignmentId,
    files: (location.state as CreatedState | null)?.failedUploads ?? [],
  }));
  useEffect(() => {
    if ((location.state as CreatedState | null)?.failedUploads)
      navigate({ pathname: location.pathname, search: location.search, hash: location.hash }, { replace: true, state: null });
  }, [location, navigate]);

  const edit = useInlineEdit(assignmentId);
  const [editingDescription, setEditingDescription] = useState(false);
  const [lockOpen, setLockOpen] = useState(false);
  const [menuOpen, setMenuOpen] = useState(false);
  const menuAnchor = useRef<HTMLButtonElement>(null);

  const canEdit = useQuery({
    queryKey: ['assignments', 'can-edit', assignmentId, department?.id],
    queryFn: () => assignmentsApi.canEdit(assignmentId, department!.id),
    enabled: department !== undefined && Number.isInteger(assignmentId),
    staleTime: 5 * 60_000,
  });
  const detail = useQuery({
    queryKey: ['assignments', 'detail', assignmentId],
    queryFn: () => assignmentsApi.detail(assignmentId),
    enabled: Number.isInteger(assignmentId),
  });
  // My work's "Viewed": noted once the task has loaded, so a 404 is not.
  const loaded = detail.isSuccess;
  useEffect(() => {
    if (loaded) assignmentsApi.recordView(assignmentId).catch(() => undefined);
  }, [assignmentId, loaded]);
  const subordinates = useQuery({
    queryKey: ['assignments', 'subordinates', assignmentId],
    queryFn: () => assignmentsApi.subordinates(assignmentId),
    enabled: Number.isInteger(assignmentId),
  });
  const parentId = detail.data?.parentId ?? null;
  const parent = useQuery({
    queryKey: ['assignments', 'detail', parentId],
    queryFn: () => assignmentsApi.detail(parentId!),
    enabled: parentId !== null,
  });

  const transfer = useTransfer({
    onDone: () => toast('Task carried over to the next year.'),
    onError: (message) => toast.error(message),
  });
  const [pickSubsOpen, setPickSubsOpen] = useState(false);
  /** The direct sub-tasks still in this year: they may go along. */
  const subsToTransfer = (subordinates.data ?? [])
    .filter((s) => !s.isTransfered)
    .map((s) => ({ id: s.id, code: s.code, name: s.name }));

  const checkTransfer = (a: AssignmentDetail, children: TransferPick[]) =>
    void transfer.check([{ id: a.id, children }], a.year + 1, {
      title: `Carry over to ${a.year + 1}?`,
      text: [
        a.parentId === null
          ? `A copy of this task is created in ${a.year + 1}.`
          : `A copy of this sub-task is created under the parent task's copy in ${a.year + 1}.`,
        children.length > 0 ? `Along with it: ${children.length} ${plural(children.length, ['sub-task', 'sub-tasks'])}.` : '',
        'This task stays as it is.',
      ]
        .filter(Boolean)
        .join(' '),
      confirmLabel: 'Carry over',
    });

  const lockMutation = useMutation({
    mutationFn: () => {
      const { isLocked, rowVersion } = detail.data!;
      return isLocked ? assignmentsApi.unlock(assignmentId, rowVersion) : assignmentsApi.lock(assignmentId, rowVersion);
    },
    onSuccess: (result) => {
      setLockOpen(false);
      queryClient.invalidateQueries({ queryKey: ['assignments'] });
      queryClient.invalidateQueries({ queryKey: ['changes', assignmentId] });
      toast(
        !result.isLocked
          ? 'Task unlocked.'
          : result.subscriptionsPurgedForUsers > 0
            ? `Task locked. Pins and notification subscriptions were removed for ${result.subscriptionsPurgedForUsers} people.`
            : 'Task locked.',
      );
    },
    onError: (error) => {
      setLockOpen(false);
      toast.error(
        error instanceof ApiError && error.status === 409
          ? 'The task changed in the meantime. Reload it and try again.'
          : "Couldn't change the lock.",
      );
    },
  });

  const reviewMutation = useMutation({
    mutationFn: (action: ReviewAction) =>
      assignmentsApi.review({ id: assignmentId, action, rowVersion: detail.data!.rowVersion }),
    onSuccess: (_res, action) => {
      queryClient.invalidateQueries({ queryKey: ['assignments'] });
      queryClient.invalidateQueries({ queryKey: ['changes', assignmentId] });
      toast(
        action === ReviewAction.Submit
          ? 'Task submitted for review.'
          : action === ReviewAction.Approve
            ? 'Task approved and marked completed.'
            : 'Task sent back for rework.',
      );
    },
    onError: (e, action) => {
      toast.error(reviewErrorMessage(e, action));
      // The page was out of date: show what the task looks like now.
      queryClient.invalidateQueries({ queryKey: ['assignments', 'detail', assignmentId] });
    },
  });

  const assignment = detail.data;
  const responsibleEditable = useResponsibleEditable(assignment);
  // The API answers 404 both for a deleted assignment and for one the reader can't see, so the
  // page doesn't say which.
  const unavailable = detail.error instanceof ApiError && (detail.error.status === 404 || detail.error.status === 403);
  useDocumentTitle(
    assignment ? `${assignment.name} (${formatAssignmentCode(assignment.code)})` : unavailable ? UNAVAILABLE : 'Task detail',
  );

  if (!assignment) {
    if (unavailable) {
      return (
        <Unavailable
          icon={LinkOffRoundedIcon}
          title={UNAVAILABLE}
          message="The task doesn't exist, was deleted, or you don't have access to it."
          action={
            <Button component={Link} to="/assignments" variant="contained">
              Back to tasks
            </Button>
          }
        />
      );
    }
    return (
      <QueryStateGate isPending={detail.isPending} error={detail.error}>
        {null}
      </QueryStateGate>
    );
  }

  // Top level = no parent (never the stored Level). Its Responsible is whoever holds the
  // position holder function now; without a function the row is left out (undefined). Below level 1
  // it is the Responsible person, "–" when there is none.
  const isTopLevel = assignment.parentId === null;
  const responsible: PersonRef | null | undefined = isTopLevel
    ? assignment.position
      ? (assignment.position.manager ?? null)
      : undefined
    : assignment.owner;

  const editable = canEdit.data === true;
  // The server's own rules: sending for review is the Solver's,
  // approving the Responsible's (top level: position holder or creator), plus admins.
  const canSubmit = assignment.canSubmitForReview;
  const canApprove = assignment.canApproveReview;

  // React Router keeps an index in history.state: > 0 means there is somewhere in the app to go back to.
  const canGoBack = ((window.history.state as { idx?: number } | null)?.idx ?? 0) > 0;
  const pinned = pins.isPinned(assignmentId);

  const copy = async (text: string, done: string) => {
    setMenuOpen(false);
    try {
      await navigator.clipboard.writeText(text);
      toast(done);
    } catch {
      toast.error("Couldn't copy.");
    }
  };

  const childActions: TableActions = {
    onOpen: (childId) => navigate(`/assignments/${childId}`),
    onOpenFull: (childId) => navigate(`/assignments/${childId}`),
    onSelectClick: () => {},
    isPinned: pins.isPinned,
    onTogglePin: pins.toggle,
  };

  return (
    <Box sx={{ maxWidth: PAGE_WIDTH, mx: 'auto' }}>
      {/* Back: to wherever the reader came from in the app; from a shared link, to the list. */}
      <Box sx={{ mb: 1.5, ml: -1 }}>
        {canGoBack ? (
          <Button size="small" color="inherit" startIcon={<ArrowBackRoundedIcon />} onClick={() => navigate(-1)} sx={{ color: 'text.secondary' }}>
            Back
          </Button>
        ) : (
          <Button size="small" color="inherit" startIcon={<ArrowBackRoundedIcon />} component={Link} to="/assignments" sx={{ color: 'text.secondary' }}>
            Tasks
          </Button>
        )}
      </Box>

      <Stack
        direction={{ xs: 'column', md: 'row' }}
        spacing={2}
        sx={{
          alignItems: { md: 'flex-start' },
          justifyContent: 'space-between',
          mb: 3.5
        }}>
        <Box sx={{ minWidth: 0 }}>
          <Typography
            variant="body2"
            sx={{
              color: 'text.secondary',
              display: 'flex',
              flexWrap: 'wrap',
              gap: 0.75,
              alignItems: 'center'
            }}>
            <Box component="span" sx={{ fontVariantNumeric: 'tabular-nums' }}>
              {formatAssignmentCode(assignment.code)}
            </Box>
            {/* the copy button sits right beside the number, as in GitHub and Linear. */}
            <Tooltip title="Copy number">
              <IconButton
                size="small"
                aria-label="Copy number"
                onClick={() => copy(formatAssignmentCode(assignment.code), 'Number copied.')}
                sx={{ fontSize: 'inherit', color: 'text.secondary', p: 0.5, ml: -0.5 }}
              >
                <ContentCopyRounded fontSize="inherit" />
              </IconButton>
            </Tooltip>
            {assignment.departments.map((u) => (
              <Chip key={u.id} size="small" variant="outlined" label={u.abbreviation || u.code} />
            ))}
            {parentId !== null && (
              <Box component="span">
                v{' '}
                <Box
                  component={Link}
                  to={`/assignments/${parentId}`}
                  sx={{ color: 'text.primary', textDecoration: 'none', '&:hover': { textDecoration: 'underline' } }}
                >
                  {parent.data ? `${formatAssignmentCode(parent.data.code)} - ${parent.data.name}` : 'the parent task'}
                </Box>
              </Box>
            )}
          </Typography>
          <TitleEditor key={assignment.id} assignment={assignment} editable={editable} edit={edit} />
          <StatusLine assignment={assignment} />
        </Box>

        <Stack
          direction="row"
          spacing={1}
          sx={{
            alignItems: 'center',
            flexShrink: 0
          }}>
          {canSubmit && (
            <Button variant="contained" onClick={() => reviewMutation.mutate(ReviewAction.Submit)} disabled={reviewMutation.isPending}>
              Submit for review
            </Button>
          )}
          {canApprove && (
            <>
              <Button sx={quiet} onClick={() => reviewMutation.mutate(ReviewAction.Reject)} disabled={reviewMutation.isPending}>
                Send back for rework
              </Button>
              <Button variant="contained" onClick={() => reviewMutation.mutate(ReviewAction.Approve)} disabled={reviewMutation.isPending}>
                Approve
              </Button>
            </>
          )}
          <PinToggle pinned={pinned} onToggle={() => pins.toggle(assignmentId)} />
          <NotificationSettingsButton assignmentId={assignmentId} />
          <Tooltip title="More actions">
            <IconButton
              ref={menuAnchor}
              size="small"
              aria-label="More actions"
              aria-haspopup="menu"
              aria-expanded={menuOpen}
              onClick={() => setMenuOpen(true)}
              sx={{ color: 'text.secondary', bgcolor: menuOpen ? 'action.hover' : undefined }}
            >
              <MoreHorizRoundedIcon />
            </IconButton>
          </Tooltip>
        </Stack>
      </Stack>

      <Menu
        anchorEl={menuAnchor.current}
        open={menuOpen}
        onClose={() => setMenuOpen(false)}
        anchorOrigin={{ vertical: 'bottom', horizontal: 'right' }}
        transformOrigin={{ vertical: 'top', horizontal: 'right' }}
        slotProps={{ list: { 'aria-label': 'More actions' } }}
      >
        <MenuItem component={Link} to={hierarchyPath(assignment.id)} onClick={() => setMenuOpen(false)}>
          <ListItemIcon><AccountTreeOutlinedIcon /></ListItemIcon>
          Show hierarchy
        </MenuItem>
        <MenuItem component={Link} to={`/assignments/${assignment.id}/report`} onClick={() => setMenuOpen(false)}>
          <ListItemIcon><PrintOutlinedIcon /></ListItemIcon>
          Print report
        </MenuItem>
        {/* The address without stray query parameters, as the list's row menu copies it. */}
        <MenuItem onClick={() => copy(`${window.location.origin}/assignments/${assignment.id}`, 'Link copied.')}>
          <ListItemIcon><LinkRoundedIcon /></ListItemIcon>
          Copy link
        </MenuItem>
        <MenuItem onClick={() => copy(formatAssignmentCode(assignment.code), 'Number copied.')}>
          <ListItemIcon><ContentCopyRounded /></ListItemIcon>
          Copy number
        </MenuItem>
        {editable && <Divider />}
        {editable && (
          <MenuItem onClick={() => { setMenuOpen(false); setLockOpen(true); }} disabled={lockMutation.isPending}>
            <ListItemIcon>{assignment.isLocked ? <LockOpenOutlinedIcon /> : <LockOutlinedIcon />}</ListItemIcon>
            {assignment.isLocked ? 'Unlock…' : 'Lock…'}
          </MenuItem>
        )}
        {/* A sub-task once its parent is in the next year: it goes under the parent's copy. */}
        {editable && !assignment.isTransfered && (assignment.parentId === null || parent.data?.isTransfered) && (
          <MenuItem
            onClick={() => {
              setMenuOpen(false);
              if (subsToTransfer.length > 0) setPickSubsOpen(true);
              else checkTransfer(assignment, []);
            }}
            disabled={transfer.busy || !transfer.ready}
          >
            <ListItemIcon><DriveFileMoveOutlinedIcon /></ListItemIcon>
            Carry over to next year…
          </MenuItem>
        )}
      </Menu>

      <Box
        sx={{
          display: 'grid',
          gap: 2.5,
          alignItems: 'start',
          gridTemplateColumns: { xs: 'minmax(0, 1fr)', md: 'minmax(0, 1fr) 320px' },
        }}
      >
        <Stack spacing={2.5} sx={{ minWidth: 0 }}>
          <Surface
            title="Description"
            action={
              editable &&
              !editingDescription && (
                <Button size="small" startIcon={<EditOutlinedIcon />} onClick={() => setEditingDescription(true)} sx={quiet}>
                  Edit
                </Button>
              )
            }
          >
            <DescriptionBody
              assignment={assignment}
              editing={editingDescription}
              onDone={() => setEditingDescription(false)}
              edit={edit}
            />
          </Surface>

          <Surface
            title={`Sub-tasks${subordinates.data?.length ? ` (${subordinates.data.length})` : ''}`}
            padding={2.5}
            action={
              canCreateSubtask(assignment) && (
                <Button size="small" startIcon={<AddIcon />} component={Link} to={newSubtaskPath(assignment.id)} sx={quiet}>
                  Create sub-task
                </Button>
              )
            }
          >
            <QueryStateGate isPending={subordinates.isPending} error={subordinates.error}>
              {subordinates.data?.length ? (
                <Box sx={{ mx: -2.5, mb: -2.5 }}>
                  <AssignmentTable
                    rows={subordinates.data}
                    flat={false}
                    selectionMode={false}
                    selected={new Set()}
                    onToggleAll={() => {}}
                    actions={childActions}
                    compact
                    scrollAfter={LONG_LIST_AFTER}
                    fillRemaining
                  />
                </Box>
              ) : (
                <EmptyState compact message="The task has no sub-tasks." />
              )}
            </QueryStateGate>
          </Surface>

          <RelatedSection assignment={assignment} editable={editable} />

          {/* Not even asked for when the reader may not see the files (it would be a 403). */}
          {assignment.canReadAttachments && (
            <AttachmentsSection
              assignmentId={assignmentId}
              year={new Date(assignment.dateStarted).getFullYear()}
              departmentCode={assignment.departments[0]?.code ?? 0}
              canWrite={editable}
              failedUploads={createdFailures.id === assignmentId ? createdFailures.files : undefined}
            />
          )}
          <CommentsSection assignmentId={assignmentId} />
          <ChangeHistory assignmentId={assignmentId} />
        </Stack>

        <Stack spacing={2.5} sx={{ minWidth: 0 }}>
          <Surface title="Details">
            <DetailFacts
              assignment={assignment}
              parent={parent.data}
              editable={editable}
              edit={edit}
              deadlineWords={<DeadlineWords assignment={assignment} />}
            />
          </Surface>

          <Surface title="People">
            <DetailPeople
              assignment={assignment}
              responsible={responsible}
              editable={editable}
              responsibleEditable={responsibleEditable}
              edit={edit}
            />
          </Surface>
        </Stack>
      </Box>

      <LockDialog
        assignmentId={assignmentId}
        isLocked={assignment.isLocked}
        open={lockOpen}
        pending={lockMutation.isPending}
        onConfirm={() => lockMutation.mutate()}
        onClose={() => setLockOpen(false)}
      />
      <TransferSubtasksDialog
        open={pickSubsOpen}
        parent={{ id: assignment.id, code: assignment.code, name: assignment.name }}
        subs={subsToTransfer}
        year={assignment.year}
        submitLabel="Continue"
        onSubmit={(picked) => {
          setPickSubsOpen(false);
          checkTransfer(assignment, picked);
        }}
        onClose={() => setPickSubsOpen(false)}
      />
      {transfer.dialog}
      {edit.dialogs}
    </Box>
  );
}

/** "· in 3 days" / "· 5 days overdue" after the date, only when the words say more than the date. */
function DeadlineWords({ assignment }: { assignment: AssignmentDetail }) {
  const deadline = deadlineText(assignment.dateOfExpectedCompletion, assignment.state);
  if (!/\p{L}/u.test(deadline.text)) return null;
  return (
    <Box component="span" sx={{ color: (t) => deadlineColor(deadline, t, t.palette.text.secondary) }}>
      {' · '}
      {deadline.text}
    </Box>
  );
}

/** State, progress, deadline and lock on one line under the name. */
function StatusLine({ assignment: a }: { assignment: AssignmentDetail }) {
  const deadline = deadlineText(a.dateOfExpectedCompletion, a.state);
  const pct = Math.max(0, Math.min(100, a.percentFinished));
  const sep = (
    <Box component="span" aria-hidden sx={{ color: 'text.disabled' }}>
      ·
    </Box>
  );

  return (
    <Stack
      direction="row"
      useFlexGap
      sx={{
        alignItems: 'center',
        flexWrap: 'wrap',
        mt: 1,
        gap: 1,
        typography: 'body2'
      }}>
      <Box component="span" sx={{ display: 'inline-flex', alignItems: 'center', gap: 0.75 }}>
        <StatusDot tone={markTone(a.state, deadline)} />
        {deadline.overdue ? 'Overdue' : assignmentStateLabel(a)}
      </Box>
      {sep}
      <Box component="span" sx={{ display: 'inline-flex', alignItems: 'center', gap: 1 }}>
        <Box
          role="meter"
          aria-valuenow={pct}
          aria-valuemin={0}
          aria-valuemax={100}
          aria-label="Progress"
          sx={{ width: 64, height: 4, borderRadius: 2, bgcolor: 'action.hover', overflow: 'hidden' }}
        >
          <Box sx={{ width: `${pct}%`, height: '100%', bgcolor: 'text.secondary' }} />
        </Box>
        <Box component="span" sx={{ fontVariantNumeric: 'tabular-nums' }}>
          {pct} % done
        </Box>
      </Box>
      {sep}
      <Box component="span" sx={{ color: (t) => deadlineColor(deadline, t, 'inherit') }}>
        {/\p{L}/u.test(deadline.text) ? deadline.text : `Due ${deadline.text}`}
      </Box>
      {a.isLocked && (
        <>
          {sep}
          <Tooltip
            title={a.lockedBy ? `Locked by ${a.lockedBy.displayName}${a.lockedAtUtc ? ` · ${formatDate(a.lockedAtUtc)}` : ''}` : 'The task is locked'}
          >
            <Box component="span" sx={{ display: 'inline-flex', alignItems: 'center', gap: 0.5 }}>
              <LockOutlinedIcon sx={{ fontSize: 16, color: 'text.secondary' }} />
              Locked
            </Box>
          </Tooltip>
        </>
      )}
      {a.canceledByAncestor && (
        // Why it is canceled and what brings it back; its own reopen is refused meanwhile.
        // An ancestor the reader may not open is not named or linked (a lock).
        <Box component="span" sx={{ flexBasis: '100%', color: 'text.secondary' }}>
          Reopens with its parent task
          {a.canceledByAncestor.id != null && (
            <>
              {' '}
              <Box
                component={Link}
                to={`/assignments/${a.canceledByAncestor.id}`}
                sx={{ color: 'text.primary', textDecoration: 'none', overflowWrap: 'anywhere', '&:hover': { textDecoration: 'underline' } }}
              >
                {formatAssignmentCode(a.canceledByAncestor.code)} - {a.canceledByAncestor.name}
              </Box>
            </>
          )}
          .
        </Box>
      )}
    </Stack>
  );
}
