import { useState } from 'react';
import AccountTreeIcon from '@mui/icons-material/AccountTree';
import AddIcon from '@mui/icons-material/Add';
import ArrowBackIcon from '@mui/icons-material/ArrowBack';
import ArrowUpwardIcon from '@mui/icons-material/ArrowUpward';
import ContentCopyIcon from '@mui/icons-material/ContentCopy';
import EditIcon from '@mui/icons-material/Edit';
import PrintIcon from '@mui/icons-material/Print';
import PushPinIcon from '@mui/icons-material/PushPin';
import PushPinOutlinedIcon from '@mui/icons-material/PushPinOutlined';
import {
  Box,
  Button,
  Chip,
  Grid,
  IconButton,
  LinearProgress,
  Paper,
  Snackbar,
  Stack,
  Table,
  TableBody,
  TableCell,
  TableContainer,
  TableHead,
  TableRow,
  Tooltip,
  Typography,
} from '@mui/material';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Link, useNavigate, useParams } from 'react-router';
import CheckCircleIcon from '@mui/icons-material/CheckCircle';
import ReplayIcon from '@mui/icons-material/Replay';
import SendIcon from '@mui/icons-material/Send';
import { AssignmentState, ReviewAction } from '../api/contracts';
import { assignmentsApi } from '../api/clients/assignments';
import { useUser } from '../auth/useUser';
import { useIsDepartmentAdmin } from '../hooks/useIsDepartmentAdmin';
import { PriorityChip, StateChip } from '../components/AssignmentChips';
import { AttachmentsSection } from '../components/AttachmentsSection';
import { ChangeHistory } from '../components/ChangeHistory';
import { CommentsSection } from '../components/CommentsSection';
import { ConfirmDialog } from '../components/ConfirmDialog';
import { EmptyState } from '../components/EmptyState';
import { NotificationSettingsButton } from '../components/NotificationSettingsButton';
import { PersonChips } from '../components/PersonChips';
import { QueryStateGate } from '../components/QueryStateGate';
import { useChosenDepartment } from '../context/department';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { formatAssignmentCode, formatDate, formatPeople } from '../lib/format';
import { safeHtml } from '../lib/sanitize';

function OverviewRow({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <Stack direction="row" spacing={1} alignItems="baseline">
      <Typography variant="body2" color="text.secondary" sx={{ minWidth: 110, flexShrink: 0 }}>
        {label}
      </Typography>
      <Typography variant="body2" component="div">
        {children}
      </Typography>
    </Stack>
  );
}


export function AssignmentDetailPage() {
  const { id } = useParams();
  const assignmentId = Number(id);
  const navigate = useNavigate();
  const { data: department } = useChosenDepartment();
  const { data: user } = useUser();
  const queryClient = useQueryClient();

  const [transferOpen, setTransferOpen] = useState(false);
  const [snackbar, setSnackbar] = useState<string | null>(null);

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

  const subordinates = useQuery({
    queryKey: ['assignments', 'subordinates', assignmentId],
    queryFn: () => assignmentsApi.subordinates(assignmentId),
    enabled: Number.isInteger(assignmentId),
  });

  const pinnedQuery = useQuery({
    queryKey: ['assignments', 'pinned'],
    queryFn: () => assignmentsApi.pinned(),
    staleTime: 60_000,
  });

  const isPinned = pinnedQuery.data?.some((p) => p.id === assignmentId) ?? false;

  const pinMutation = useMutation({
    mutationFn: () =>
      isPinned
        ? assignmentsApi.unpin(assignmentId, user!.id!)
        : assignmentsApi.pin(assignmentId, user!.id!),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['assignments', 'pinned'] });
      setSnackbar(isPinned ? 'Úkol byl odepnut.' : 'Úkol byl připnut.');
    },
    onError: () => setSnackbar('Nepodařilo se změnit stav připnutí.'),
  });

  const transferMutation = useMutation({
    mutationFn: () =>
      assignmentsApi.transfer({
        assTransferData: [{ id: assignmentId, reservations: [], childrenToTransfer: [] }],
        authorGuid: user!.id!,
      }),
    onSuccess: () => {
      setTransferOpen(false);
      setSnackbar('Úkol byl přenesen do dalšího roku.');
    },
    onError: () => {
      setTransferOpen(false);
      setSnackbar('Nepodařilo se přenést úkol do dalšího roku.');
    },
  });

  const isDepartmentAdmin = useIsDepartmentAdmin();

  const reviewMutation = useMutation({
    mutationFn: (action: ReviewAction) =>
      assignmentsApi.review({
        id: assignmentId,
        action,
        rowVersion: detail.data!.rowVersion,
      }),
    onSuccess: (_res, action) => {
      queryClient.invalidateQueries({ queryKey: ['assignments'] });
      queryClient.invalidateQueries({ queryKey: ['changes', assignmentId] });
      setSnackbar(
        action === ReviewAction.Submit
          ? 'Úkol byl odeslán ke kontrole.'
          : action === ReviewAction.Approve
            ? 'Úkol byl schválen a označen jako splněný.'
            : 'Úkol byl vrácen k přepracování.',
      );
    },
    onError: () => setSnackbar('Akci kontroly se nepodařilo provést. Načtěte úkol znovu.'),
  });

  const assignment = detail.data;
  useDocumentTitle(assignment ? `Detail úkolu č. ${formatAssignmentCode(assignment.code)}` : 'Detail úkolu');

  return (
    <QueryStateGate isPending={detail.isPending} error={detail.error}>
      {assignment && (
        <Stack spacing={3}>
          <div>
            <Stack direction="row" spacing={1} sx={{ mb: 1 }} flexWrap="wrap">
              <Button size="small" startIcon={<ArrowBackIcon />} onClick={() => navigate(-1)}>
                Zpět
              </Button>
              {assignment.parentId !== null && (
                <Button
                  size="small"
                  startIcon={<ArrowUpwardIcon />}
                  component={Link}
                  to={`/assignments/${assignment.parentId}`}
                >
                  Nadřízený úkol
                </Button>
              )}
              {canEdit.data === true && (
                <Button
                  size="small"
                  variant="outlined"
                  startIcon={<EditIcon />}
                  component={Link}
                  to={`/assignments/${assignment.id}/edit`}
                >
                  Upravit
                </Button>
              )}
              {canEdit.data === true &&
                assignment.state === AssignmentState.Ongoing &&
                assignment.percentFinished === 100 && (
                  <Button
                    size="small"
                    variant="outlined"
                    color="warning"
                    startIcon={<SendIcon />}
                    onClick={() => reviewMutation.mutate(ReviewAction.Submit)}
                    disabled={reviewMutation.isPending}
                  >
                    Odeslat ke kontrole
                  </Button>
                )}
              {assignment.state === AssignmentState.InReview &&
                (!!user?.id &&
                  (user.id === assignment.createdBy.guid ||
                    user.id === assignment.owner?.person?.guid ||
                    isDepartmentAdmin.data === true)) && (
                  <>
                    <Button
                      size="small"
                      variant="contained"
                      color="success"
                      startIcon={<CheckCircleIcon />}
                      onClick={() => reviewMutation.mutate(ReviewAction.Approve)}
                      disabled={reviewMutation.isPending}
                    >
                      Schválit
                    </Button>
                    <Button
                      size="small"
                      variant="outlined"
                      color="error"
                      startIcon={<ReplayIcon />}
                      onClick={() => reviewMutation.mutate(ReviewAction.Reject)}
                      disabled={reviewMutation.isPending}
                    >
                      Vrátit k přepracování
                    </Button>
                  </>
                )}
              <Tooltip title={isPinned ? 'Odepnout' : 'Připnout'}>
                <IconButton
                  size="small"
                  color={isPinned ? 'primary' : 'default'}
                  onClick={() => pinMutation.mutate()}
                  disabled={pinMutation.isPending || !user?.id}
                >
                  {isPinned ? (
                    <PushPinIcon fontSize="small" />
                  ) : (
                    <PushPinOutlinedIcon fontSize="small" />
                  )}
                </IconButton>
              </Tooltip>
              <Tooltip title="Zobrazit hierarchii">
                <IconButton
                  size="small"
                  component={Link}
                  to={`/assignments/${assignment.id}/hierarchy`}
                >
                  <AccountTreeIcon fontSize="small" />
                </IconButton>
              </Tooltip>
              <NotificationSettingsButton assignmentId={assignmentId} />
              <Tooltip title="Tisknout report">
                <IconButton size="small" component={Link} to={`/assignments/${assignment.id}/report`}>
                  <PrintIcon fontSize="small" />
                </IconButton>
              </Tooltip>
              {canEdit.data === true && assignment.level === 0 && (
                <Tooltip title="Přenést do dalšího roku">
                  <IconButton
                    size="small"
                    onClick={() => setTransferOpen(true)}
                    disabled={transferMutation.isPending}
                  >
                    <ContentCopyIcon fontSize="small" />
                  </IconButton>
                </Tooltip>
              )}
            </Stack>
            <Stack direction="row" spacing={2} alignItems="center" flexWrap="wrap" useFlexGap>
              <Typography variant="h5" component="h1">
                {formatAssignmentCode(assignment.code)} — {assignment.name}
              </Typography>
              <StateChip state={assignment.state} />
              <PriorityChip priority={assignment.priority} />
              {assignment.departments.map((u) => (
                <Chip key={u.id} size="small" color="primary" label={u.abbreviation || u.code} />
              ))}
            </Stack>
            <Stack direction="row" spacing={2} alignItems="center" sx={{ mt: 1.5, maxWidth: 480 }}>
              <Box sx={{ flexGrow: 1 }}>
                <LinearProgress
                  variant="determinate"
                  value={assignment.percentFinished}
                  color={assignment.percentFinished === 100 ? 'success' : 'primary'}
                />
              </Box>
              <Typography variant="body2">{assignment.percentFinished} %</Typography>
            </Stack>
          </div>

          <Grid container spacing={3}>
            <Grid size={{ xs: 12, md: 7 }}>
              <Paper variant="outlined" sx={{ p: 2.5, height: '100%' }}>
                <Typography variant="subtitle1" sx={{ mb: 1.5 }}>
                  Základní údaje
                </Typography>
                <Stack spacing={1.25}>
                  <OverviewRow label="Popis">
                    {assignment.description ? (
                      <Box
                        component="span"
                        sx={{
                          '& p': { margin: '0 0 0.4em' },
                          '& p:last-child': { marginBottom: 0 },
                          '& ul, & ol': { paddingLeft: '1.5em', margin: '0 0 0.4em' },
                          '& li p': { margin: 0 },
                        }}
                        dangerouslySetInnerHTML={{ __html: safeHtml(assignment.description) }}
                      />
                    ) : (
                      '–'
                    )}
                  </OverviewRow>
                  <OverviewRow label="Kategorie">{assignment.category?.catName ?? '–'}</OverviewRow>
                  <OverviewRow label="Celky">
                    {assignment.sections.length === 0
                      ? '–'
                      : assignment.sections.map((c) => c.milName).join(', ')}
                  </OverviewRow>
                  <OverviewRow label="Štítky">
                    {assignment.tags.length === 0 ? (
                      '–'
                    ) : (
                      <Stack direction="row" spacing={0.5} component="span">
                        {assignment.tags.map((tag) => (
                          <Chip key={tag.id} size="small" label={tag.name} />
                        ))}
                      </Stack>
                    )}
                  </OverviewRow>
                  <OverviewRow label="Zahájeno">{formatDate(assignment.dateStarted)}</OverviewRow>
                  <OverviewRow label="Termín">
                    {formatDate(assignment.dateOfExpectedCompletion)}
                  </OverviewRow>
                  {assignment.dateClosed && (
                    <OverviewRow label="Uzavřeno">
                      {formatDate(assignment.dateClosed)}
                    </OverviewRow>
                  )}
                  {assignment.owner && (
                    <OverviewRow label="Vlastník">
                      {assignment.owner.abbreviation} — {assignment.owner.fullName}
                      {assignment.owner.person && ` (${assignment.owner.person.displayName})`}
                    </OverviewRow>
                  )}
                </Stack>
              </Paper>
            </Grid>

            <Grid size={{ xs: 12, md: 5 }}>
              <Paper variant="outlined" sx={{ p: 2.5, height: '100%' }}>
                <Typography variant="subtitle1" sx={{ mb: 1.5 }}>
                  Osoby
                </Typography>
                <Stack spacing={1.25}>
                  <PersonChips label="Zadal" people={[assignment.createdBy]} />
                  <PersonChips label="Řešitelé" people={assignment.solverList} />
                  <PersonChips label="Součinnost" people={assignment.coworkers} />
                  <PersonChips label="Informováni" people={assignment.informed} />
                </Stack>
              </Paper>
            </Grid>
          </Grid>

          <Paper variant="outlined">
            <Stack
              direction="row"
              alignItems="center"
              justifyContent="space-between"
              sx={{ p: 2.5, pb: 1.5 }}
            >
              <Typography variant="subtitle1">Podřízené úkoly</Typography>
              {assignment.state !== AssignmentState.Completed && (
                <Button
                  size="small"
                  variant="outlined"
                  startIcon={<AddIcon />}
                  component={Link}
                  to={`/assignments/new?parentId=${assignment.id}`}
                >
                  Vytvořit podřízený úkol
                </Button>
              )}
            </Stack>
            <QueryStateGate isPending={subordinates.isPending} error={subordinates.error}>
              {subordinates.data?.length === 0 ? (
                <EmptyState message="Úkol nemá žádné podřízené úkoly." />
              ) : (
                <TableContainer>
                  <Table size="small">
                    <TableHead>
                      <TableRow>
                        <TableCell>Číslo</TableCell>
                        <TableCell>Název</TableCell>
                        <TableCell>Stav</TableCell>
                        <TableCell>Řešitelé</TableCell>
                        <TableCell>Termín</TableCell>
                        <TableCell align="right">Splněno</TableCell>
                      </TableRow>
                    </TableHead>
                    <TableBody>
                      {subordinates.data?.map((sub) => (
                        <TableRow
                          key={sub.id}
                          hover
                          sx={{ cursor: 'pointer' }}
                          onClick={() => navigate(`/assignments/${sub.id}`)}
                        >
                          <TableCell sx={{ whiteSpace: 'nowrap' }}>{formatAssignmentCode(sub.code)}</TableCell>
                          <TableCell>{sub.name}</TableCell>
                          <TableCell>
                            <StateChip state={sub.state} />
                          </TableCell>
                          <TableCell>{formatPeople(sub.solverList)}</TableCell>
                          <TableCell sx={{ whiteSpace: 'nowrap' }}>
                            {formatDate(sub.dateOfExpectedCompletion)}
                          </TableCell>
                          <TableCell align="right">{sub.percentFinished} %</TableCell>
                        </TableRow>
                      ))}
                    </TableBody>
                  </Table>
                </TableContainer>
              )}
            </QueryStateGate>
          </Paper>

          <AttachmentsSection
            assignmentId={assignmentId}
            year={new Date(assignment.dateStarted).getFullYear()}
            departmentCode={assignment.departments[0]?.code ?? 0}
          />

          <CommentsSection assignmentId={assignmentId} />

          <ChangeHistory assignmentId={assignmentId} />
        </Stack>
      )}

      <ConfirmDialog
        open={transferOpen}
        title="Přenést do dalšího roku"
        text="Opravdu si přejete vytvořit kopii tohoto úkolu v novém roce?"
        confirmLabel="Přenést"
        confirmColor="primary"
        onConfirm={() => transferMutation.mutate()}
        onClose={() => setTransferOpen(false)}
      />

      <Snackbar
        open={snackbar !== null}
        autoHideDuration={3000}
        onClose={() => setSnackbar(null)}
        message={snackbar}
      />
    </QueryStateGate>
  );
}
