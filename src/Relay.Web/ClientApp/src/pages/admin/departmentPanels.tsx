import { useState } from 'react';
import AddIcon from '@mui/icons-material/Add';
import AddModeratorIcon from '@mui/icons-material/AddModerator';
import DeleteOutlineIcon from '@mui/icons-material/DeleteOutline';
import EditIcon from '@mui/icons-material/Edit';
import {
  Alert,
  Box,
  Button,
  Checkbox,
  Chip,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  FormControlLabel,
  Grid,
  IconButton,
  LinearProgress,
  MenuItem,
  Paper,
  Stack,
  Table,
  TableBody,
  TableCell,
  TableContainer,
  TableHead,
  TableRow,
  TextField,
  Tooltip,
  Typography,
} from '@mui/material';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useUser } from '../../auth/useUser';
import {
  categoriesAdminApi,
  sectionsAdminApi,
  positionsAdminApi,
  reservationsApi,
  departmentAdminsApi,
} from '../../api/clients/admin';
import { assignmentsApi } from '../../api/clients/assignments';
import { categoriesApi, sectionsLookupApi, positionsApi } from '../../api/clients/lookups';
import type {
  AssignmentListItem,
  PositionLookup,
  PersonRef,
} from '../../api/contracts';
import { ApiError } from '../../api/http';
import { ConfirmDialog } from '../../components/ConfirmDialog';
import { EmptyState } from '../../components/EmptyState';
import { FormDialog } from '../../components/FormDialog';
import { QueryStateGate } from '../../components/QueryStateGate';
import { SinglePersonPicker } from '../../components/SinglePersonPicker';
import { useSelectedYear } from '../../context/year';
import { currentYear, formatAssignmentCode } from '../../lib/format';

export type Notify = (message: string) => void;

function mutationErrorText(error: unknown): string {
  return error instanceof ApiError && error.message.length < 200
    ? error.message
    : 'Operace se nezdařila. Zkuste to prosím znovu.';
}





export function CategoriesPanel({ departmentId, notify }: { departmentId: number; notify: Notify }) {
  const queryClient = useQueryClient();
  const list = useQuery({ queryKey: ['categories', departmentId], queryFn: () => categoriesApi.forDepartment(departmentId) });

  const [dialog, setDialog] = useState<{ id: number | null; name: string } | null>(null);

  const save = useMutation({
    mutationFn: () =>
      dialog!.id === null
        ? categoriesAdminApi.add(dialog!.name.trim(), departmentId)
        : categoriesAdminApi.update(dialog!.id, dialog!.name.trim(), departmentId),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['categories', departmentId] });
      notify(dialog!.id === null ? 'Kategorie byla přidána.' : 'Kategorie byla přejmenována.');
      setDialog(null);
    },
  });

  return (
    <PanelShell
      title="Kategorie"
      subtitle="Kategorie pro členění úkolů útvaru. Kategorie nelze mazat, pouze přejmenovat."
      onAdd={() => setDialog({ id: null, name: '' })}
      addLabel="Přidat kategorii"
    >
      <QueryStateGate isPending={list.isPending} error={list.error}>
        {list.data?.length === 0 ? (
          <EmptyState message="Útvar zatím nemá žádné kategorie." />
        ) : (
          <TableContainer>
            <Table size="small">
              <TableHead>
                <TableRow>
                  <TableCell>Název</TableCell>
                  <TableCell align="right" width={80} />
                </TableRow>
              </TableHead>
              <TableBody>
                {list.data?.map((category) => (
                  <TableRow key={category.id} hover>
                    <TableCell>{category.name}</TableCell>
                    <TableCell align="right">
                      <Tooltip title="Přejmenovat">
                        <IconButton size="small" onClick={() => setDialog({ id: category.id, name: category.name })}>
                          <EditIcon fontSize="small" />
                        </IconButton>
                      </Tooltip>
                    </TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </TableContainer>
        )}
      </QueryStateGate>

      <FormDialog
        open={dialog !== null}
        title={dialog?.id === null ? 'Nová kategorie' : 'Přejmenovat kategorii'}
        submitDisabled={(dialog?.name.trim() ?? '') === ''}
        pending={save.isPending}
        onSubmit={() => save.mutate()}
        onClose={() => setDialog(null)}
      >
        <TextField
          autoFocus
          label="Název kategorie"
          size="small"
          value={dialog?.name ?? ''}
          onChange={(e) => setDialog((d) => d && { ...d, name: e.target.value })}
        />
        {save.isError && <Alert severity="error">{mutationErrorText(save.error)}</Alert>}
      </FormDialog>
    </PanelShell>
  );
}





export function SectionsPanel({ departmentId, notify }: { departmentId: number; notify: Notify }) {
  const queryClient = useQueryClient();
  const list = useQuery({ queryKey: ['sections', departmentId], queryFn: () => sectionsLookupApi.forDepartment(departmentId) });

  const [dialog, setDialog] = useState<{ id: number | null; name: string } | null>(null);
  const [toDelete, setToDelete] = useState<{ id: number; name: string } | null>(null);
  const [deleteBlocked, setDeleteBlocked] = useState<string | null>(null);

  const invalidate = () => queryClient.invalidateQueries({ queryKey: ['sections', departmentId] });

  const save = useMutation({
    mutationFn: () =>
      dialog!.id === null
        ? sectionsAdminApi.create(dialog!.name.trim(), departmentId)
        : sectionsAdminApi.update(dialog!.id, dialog!.name.trim()),
    onSuccess: () => {
      invalidate();
      notify(dialog!.id === null ? 'Celek byl přidán.' : 'Celek byl přejmenován.');
      setDialog(null);
    },
  });

  const requestDelete = useMutation({
    mutationFn: async (section: { id: number; name: string }) => {
      
      const used = await sectionsAdminApi.hasAssignments(section.id);
      if (used) {
        setDeleteBlocked(`Celek „${section.name}" nelze smazat, protože má přiřazené úkoly.`);
        return;
      }
      setToDelete(section);
    },
  });

  const doDelete = useMutation({
    mutationFn: (id: number) => sectionsAdminApi.remove(id),
    onSuccess: () => {
      invalidate();
      notify('Celek byl smazán.');
    },
    onSettled: () => setToDelete(null),
  });

  return (
    <PanelShell
      title="Celky"
      subtitle="Organizační celky útvaru, ke kterým se přiřazují úkoly."
      onAdd={() => setDialog({ id: null, name: '' })}
      addLabel="Přidat celek"
    >
      {deleteBlocked !== null && (
        <Alert severity="warning" onClose={() => setDeleteBlocked(null)} sx={{ mb: 2 }}>
          {deleteBlocked}
        </Alert>
      )}
      <QueryStateGate isPending={list.isPending} error={list.error}>
        {list.data?.length === 0 ? (
          <EmptyState message="Útvar zatím nemá žádné celky." />
        ) : (
          <TableContainer>
            <Table size="small">
              <TableHead>
                <TableRow>
                  <TableCell>Název</TableCell>
                  <TableCell align="right" width={110} />
                </TableRow>
              </TableHead>
              <TableBody>
                {list.data?.map((section) => (
                  <TableRow key={section.id} hover>
                    <TableCell>{section.name}</TableCell>
                    <TableCell align="right">
                      <Tooltip title="Přejmenovat">
                        <IconButton size="small" onClick={() => setDialog({ id: section.id, name: section.name })}>
                          <EditIcon fontSize="small" />
                        </IconButton>
                      </Tooltip>
                      <Tooltip title="Smazat">
                        <IconButton
                          size="small"
                          disabled={requestDelete.isPending}
                          onClick={() => requestDelete.mutate(section)}
                        >
                          <DeleteOutlineIcon fontSize="small" />
                        </IconButton>
                      </Tooltip>
                    </TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </TableContainer>
        )}
      </QueryStateGate>

      <FormDialog
        open={dialog !== null}
        title={dialog?.id === null ? 'Nový celek' : 'Přejmenovat celek'}
        submitDisabled={(dialog?.name.trim() ?? '') === ''}
        pending={save.isPending}
        onSubmit={() => save.mutate()}
        onClose={() => setDialog(null)}
      >
        <TextField
          autoFocus
          label="Název celku"
          size="small"
          value={dialog?.name ?? ''}
          onChange={(e) => setDialog((d) => d && { ...d, name: e.target.value })}
        />
        {save.isError && <Alert severity="error">{mutationErrorText(save.error)}</Alert>}
      </FormDialog>

      <ConfirmDialog
        open={toDelete !== null}
        title="Smazat celek"
        text={`Opravdu chcete smazat celek „${toDelete?.name}"?`}
        onConfirm={() => toDelete && doDelete.mutate(toDelete.id)}
        onClose={() => setToDelete(null)}
      />
    </PanelShell>
  );
}





interface ManagerDialogState {
  id: number | null;
  abbreviation: string;
  positionName: string;
  manager: PersonRef | null;
}

export function PositionsPanel({ departmentId, notify }: { departmentId: number; notify: Notify }) {
  const queryClient = useQueryClient();
  const list = useQuery({
    queryKey: ['positions', departmentId],
    queryFn: () => positionsApi.forDepartment(departmentId),
  });

  const [dialog, setDialog] = useState<ManagerDialogState | null>(null);

  const save = useMutation({
    mutationFn: () => {
      const d = dialog!;
      const request = {
        abbreviation: d.abbreviation.trim(),
        positionName: d.positionName.trim(),
        managerGuid: d.manager?.guid ?? '',
      };
      return d.id === null
        ? positionsAdminApi.add({ ...request, departmentId })
        : positionsAdminApi.update(d.id, request);
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['positions', departmentId] });
      notify(dialog!.id === null ? 'Funkce byla přidána.' : 'Funkce byla upravena.');
      setDialog(null);
    },
  });

  const openEdit = (mf: PositionLookup) =>
    setDialog({ id: mf.id, abbreviation: mf.abbreviation, positionName: mf.positionName, manager: mf.manager });

  const dialogValid =
    dialog !== null && dialog.abbreviation.trim() !== '' && dialog.positionName.trim() !== '' && dialog.manager !== null;

  return (
    <PanelShell
      title="Funkcionáři"
      subtitle="Funkce útvaru (zadavatelé úkolů) a osoby, které je zastávají."
      onAdd={() => setDialog({ id: null, abbreviation: '', positionName: '', manager: null })}
      addLabel="Přidat funkci"
    >
      <QueryStateGate isPending={list.isPending} error={list.error}>
        {list.data?.length === 0 ? (
          <EmptyState message="Útvar zatím nemá žádné funkce." />
        ) : (
          <TableContainer>
            <Table size="small">
              <TableHead>
                <TableRow>
                  <TableCell>Zkratka</TableCell>
                  <TableCell>Název funkce</TableCell>
                  <TableCell>Osoba</TableCell>
                  <TableCell align="right" width={80} />
                </TableRow>
              </TableHead>
              <TableBody>
                {list.data?.map((mf) => (
                  <TableRow key={mf.id} hover>
                    <TableCell>
                      <Chip size="small" label={mf.abbreviation} />
                    </TableCell>
                    <TableCell>{mf.positionName}</TableCell>
                    <TableCell>{mf.manager?.displayName ?? '–'}</TableCell>
                    <TableCell align="right">
                      <Tooltip title="Upravit">
                        <IconButton size="small" onClick={() => openEdit(mf)}>
                          <EditIcon fontSize="small" />
                        </IconButton>
                      </Tooltip>
                    </TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </TableContainer>
        )}
      </QueryStateGate>

      <FormDialog
        open={dialog !== null}
        title={dialog?.id === null ? 'Nová funkce' : 'Upravit funkci'}
        submitDisabled={!dialogValid}
        pending={save.isPending}
        onSubmit={() => save.mutate()}
        onClose={() => setDialog(null)}
      >
        <TextField
          autoFocus
          label="Zkratka"
          size="small"
          value={dialog?.abbreviation ?? ''}
          onChange={(e) => setDialog((d) => d && { ...d, abbreviation: e.target.value })}
        />
        <TextField
          label="Název funkce"
          size="small"
          value={dialog?.positionName ?? ''}
          onChange={(e) => setDialog((d) => d && { ...d, positionName: e.target.value })}
        />
        <SinglePersonPicker
          label="Osoba"
          required
          value={dialog?.manager ?? null}
          onChange={(manager) => setDialog((d) => d && { ...d, manager })}
        />
        {save.isError && <Alert severity="error">{mutationErrorText(save.error)}</Alert>}
      </FormDialog>
    </PanelShell>
  );
}





interface ReservationDialogState {
  number: string;
  owner: PersonRef | null;
  note: string;
}

export function ReservationsPanel({ departmentId, notify }: { departmentId: number; notify: Notify }) {
  const queryClient = useQueryClient();
  const { data: user } = useUser();
  const [year, setYear] = useState(currentYear);
  const [dialog, setDialog] = useState<ReservationDialogState | null>(null);
  const [toDelete, setToDelete] = useState<{ guid: string; number: number } | null>(null);

  const list = useQuery({
    queryKey: ['reservations', departmentId, year],
    queryFn: () => reservationsApi.list(departmentId, year),
  });

  const invalidate = () => queryClient.invalidateQueries({ queryKey: ['reservations', departmentId, year] });

  const create = useMutation({
    mutationFn: () =>
      reservationsApi.create({
        reservedNumber: Number(dialog!.number),
        departmentId,
        assignment: null,
        owner: dialog!.owner!.guid,
        note: dialog!.note,
        year,
      }),
    onSuccess: () => {
      invalidate();
      notify('Číslo bylo rezervováno.');
      setDialog(null);
    },
  });

  const remove = useMutation({
    mutationFn: (guid: string) => reservationsApi.remove(guid),
    onSuccess: () => {
      invalidate();
      notify('Rezervace byla zrušena.');
    },
    onSettled: () => setToDelete(null),
  });

  const numberValid = /^\d{1,3}$/.test(dialog?.number ?? '') && Number(dialog?.number) > 0;

  return (
    <PanelShell
      title="Rezervace čísel úkolu"
      subtitle="Rezervovaná čísla hlavních úkolů pro daný rok."
      onAdd={() => setDialog({ number: '', owner: user ? { displayName: user.name ?? '', guid: user.id ?? '', username: '', email: '' } : null, note: '' })}
      addLabel="Rezervovat číslo"
      headerExtras={
        <TextField select size="small" label="Rok" value={year} onChange={(e) => setYear(Number(e.target.value))} sx={{ width: 110 }}>
          {[currentYear, currentYear + 1].map((y) => (
            <MenuItem key={y} value={y}>
              {y}
            </MenuItem>
          ))}
        </TextField>
      }
    >
      <QueryStateGate isPending={list.isPending} error={list.error}>
        {list.data?.length === 0 ? (
          <EmptyState message={`Pro rok ${year} nejsou žádné rezervace.`} />
        ) : (
          <TableContainer>
            <Table size="small">
              <TableHead>
                <TableRow>
                  <TableCell width={90}>Číslo</TableCell>
                  <TableCell>Vlastník</TableCell>
                  <TableCell>Poznámka</TableCell>
                  <TableCell>Stav</TableCell>
                  <TableCell align="right" width={80} />
                </TableRow>
              </TableHead>
              <TableBody>
                {list.data?.map((reservation) => (
                  <TableRow key={reservation.guid} hover>
                    <TableCell>
                      <Chip size="small" color="primary" variant="outlined" label={String(reservation.number).padStart(3, '0')} />
                    </TableCell>
                    <TableCell>{reservation.owner.displayName}</TableCell>
                    <TableCell>{reservation.note || '–'}</TableCell>
                    <TableCell>
                      {reservation.assignmentId !== null ? (
                        <Chip size="small" color="success" label={`Použito: ${reservation.assignmentName}`} />
                      ) : (
                        <Chip size="small" variant="outlined" label="Volné" />
                      )}
                    </TableCell>
                    <TableCell align="right">
                      <Tooltip title={reservation.assignmentId !== null ? 'Použitou rezervaci nelze zrušit' : 'Zrušit rezervaci'}>
                        <span>
                          <IconButton
                            size="small"
                            disabled={reservation.assignmentId !== null}
                            onClick={() => setToDelete({ guid: reservation.guid, number: reservation.number })}
                          >
                            <DeleteOutlineIcon fontSize="small" />
                          </IconButton>
                        </span>
                      </Tooltip>
                    </TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </TableContainer>
        )}
      </QueryStateGate>

      <FormDialog
        open={dialog !== null}
        title={`Rezervovat číslo pro rok ${year}`}
        submitLabel="Rezervovat"
        submitDisabled={!numberValid || dialog?.owner === null}
        pending={create.isPending}
        onSubmit={() => create.mutate()}
        onClose={() => setDialog(null)}
      >
        <TextField
          autoFocus
          label="Číslo (1–999)"
          size="small"
          value={dialog?.number ?? ''}
          onChange={(e) => setDialog((d) => d && { ...d, number: e.target.value })}
        />
        <SinglePersonPicker
          label="Vlastník rezervace"
          required
          value={dialog?.owner ?? null}
          onChange={(owner) => setDialog((d) => d && { ...d, owner })}
        />
        <TextField
          label="Poznámka"
          size="small"
          value={dialog?.note ?? ''}
          onChange={(e) => setDialog((d) => d && { ...d, note: e.target.value })}
        />
        {create.isError && <Alert severity="error">{mutationErrorText(create.error)}</Alert>}
      </FormDialog>

      <ConfirmDialog
        open={toDelete !== null}
        title="Zrušit rezervaci"
        text={`Opravdu chcete zrušit rezervaci čísla ${toDelete?.number}?`}
        confirmLabel="Zrušit rezervaci"
        onConfirm={() => toDelete && remove.mutate(toDelete.guid)}
        onClose={() => setToDelete(null)}
      />
    </PanelShell>
  );
}





type MarkedEntry = {
  id: number;
  code: string;
  name: string;
  children: Array<{ id: number; code: string; name: string }>;
};

export function TransferPanel({ departmentId, notify }: { departmentId: number; notify: Notify }) {
  const { year: globalYear } = useSelectedYear();
  const { data: user } = useUser();
  const queryClient = useQueryClient();

  const [year, setYear] = useState(globalYear);
  const [markedForTransfer, setMarkedForTransfer] = useState<MarkedEntry[]>([]);
  const [subDialog, setSubDialog] = useState<{
    parent: { id: number; code: string; name: string };
    subs: AssignmentListItem[];
    selected: Set<number>;
  } | null>(null);
  const [subLoading, setSubLoading] = useState(false);
  const [submitting, setSubmitting] = useState(false);
  const [codeFilter, setCodeFilter] = useState('');
  const [nameFilter, setNameFilter] = useState('');

  const primaryBase = useQuery({
    queryKey: ['assignments', 'primarybase', year, departmentId],
    queryFn: () => assignmentsApi.primaryBase(year, departmentId),
  });

  const markedIds = new Set(markedForTransfer.map((m) => m.id));
  const notTransferred = (primaryBase.data ?? []).filter(
    (a) =>
      !a.isTransfered &&
      !markedIds.has(a.id) &&
      a.code.replace(/\s/g, '').includes(codeFilter.replace(/\s/g, '')) &&
      a.name.toLowerCase().includes(nameFilter.toLowerCase()),
  );
  const alreadyTransferred = (primaryBase.data ?? []).filter((a) => a.isTransfered);

  const openSubDialog = async (item: { id: number; code: string; name: string }) => {
    setSubLoading(true);
    try {
      const subs = await assignmentsApi.subordinates(item.id);
      if (subs.length === 0) {
        setMarkedForTransfer((prev) => [...prev, { ...item, children: [] }]);
      } else {
        setSubDialog({ parent: item, subs, selected: new Set() });
      }
    } finally {
      setSubLoading(false);
    }
  };

  const confirmSubDialog = () => {
    if (!subDialog) return;
    const children = subDialog.subs
      .filter((s) => subDialog.selected.has(s.id))
      .map((s) => ({ id: s.id, code: s.code, name: s.name }));
    setMarkedForTransfer((prev) => [...prev, { ...subDialog.parent, children }]);
    setSubDialog(null);
  };

  const handleTransfer = async () => {
    if (!user?.id || markedForTransfer.length === 0) return;
    setSubmitting(true);
    try {
      await assignmentsApi.transfer({
        assTransferData: markedForTransfer.map((m) => ({
          id: m.id,
          reservations: [],
          childrenToTransfer: m.children.map((c) => ({ id: c.id, reservations: [], childrenToTransfer: [] })),
        })),
        authorGuid: user.id,
      });
      notify(`${markedForTransfer.length} úkol(ů) byl přesunut do roku ${year + 1}.`);
      setMarkedForTransfer([]);
      queryClient.invalidateQueries({ queryKey: ['assignments', 'primarybase', year, departmentId] });
    } catch {
      notify('Přesun se nezdařil. Zkuste to prosím znovu.');
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <PanelShell
      title={`Přesun z roku ${year} do ${year + 1}`}
      subtitle="Vyberte hlavní úkoly a přesuňte je do následujícího roku."
      headerExtras={
        <TextField
          select
          size="small"
          label="Rok"
          value={year}
          onChange={(e) => {
            setYear(Number(e.target.value));
            setMarkedForTransfer([]);
          }}
          sx={{ width: 110 }}
        >
          {[currentYear - 1, currentYear, currentYear + 1].map((y) => (
            <MenuItem key={y} value={y}>
              {y}
            </MenuItem>
          ))}
        </TextField>
      }
    >
      <QueryStateGate isPending={primaryBase.isPending} error={primaryBase.error}>
        <Grid container spacing={2}>
          {}
          <Grid size={{ xs: 12, md: 6 }}>
            <Paper variant="outlined" sx={{ p: 1.5 }}>
              <Typography variant="subtitle2" sx={{ mb: 1 }}>
                Nezkopírované ({notTransferred.length + markedForTransfer.length} celkem)
              </Typography>
              <Stack direction="row" spacing={1} sx={{ mb: 1 }}>
                <TextField
                  size="small"
                  label="Číslo"
                  value={codeFilter}
                  onChange={(e) => setCodeFilter(e.target.value)}
                  sx={{ width: 100 }}
                />
                <TextField
                  size="small"
                  label="Název"
                  value={nameFilter}
                  onChange={(e) => setNameFilter(e.target.value)}
                  sx={{ flexGrow: 1 }}
                />
              </Stack>
              {subLoading && <LinearProgress sx={{ mb: 1 }} />}
              <Stack spacing={0.5} sx={{ maxHeight: 360, overflowY: 'auto' }}>
                {notTransferred.length === 0 ? (
                  <Typography variant="body2" color="text.secondary">
                    {codeFilter || nameFilter ? 'Žádné výsledky.' : 'Všechny úkoly jsou již přesunuty nebo zvoleny.'}
                  </Typography>
                ) : (
                  notTransferred.map((a) => (
                    <Chip
                      key={a.id}
                      label={`${formatAssignmentCode(a.code)} — ${a.name}`}
                      size="small"
                      onClick={() => openSubDialog({ id: a.id, code: a.code, name: a.name })}
                      sx={{ justifyContent: 'flex-start', cursor: 'pointer' }}
                    />
                  ))
                )}
              </Stack>
            </Paper>
          </Grid>

          {}
          <Grid size={{ xs: 12, md: 6 }}>
            <Paper variant="outlined" sx={{ p: 1.5 }}>
              <Stack direction="row" alignItems="center" justifyContent="space-between" sx={{ mb: 1 }}>
                <Typography variant="subtitle2">K přesunutí ({markedForTransfer.length})</Typography>
                <Button
                  variant="contained"
                  size="small"
                  disabled={markedForTransfer.length === 0 || submitting || !user?.id}
                  onClick={handleTransfer}
                >
                  {submitting ? 'Přesouvám…' : `Přesunout do ${year + 1}`}
                </Button>
              </Stack>
              <Stack spacing={0.5} sx={{ maxHeight: 360, overflowY: 'auto' }}>
                {markedForTransfer.length === 0 ? (
                  <Typography variant="body2" color="text.secondary">
                    Klikněte na úkol vlevo pro přidání.
                  </Typography>
                ) : (
                  markedForTransfer.map((m) => (
                    <Box key={m.id}>
                      <Chip
                        label={`${formatAssignmentCode(m.code)} — ${m.name}`}
                        size="small"
                        color="primary"
                        onDelete={() => setMarkedForTransfer((prev) => prev.filter((x) => x.id !== m.id))}
                        sx={{ justifyContent: 'flex-start' }}
                      />
                      {m.children.map((c) => (
                        <Chip
                          key={c.id}
                          label={`↳ ${formatAssignmentCode(c.code)} — ${c.name}`}
                          size="small"
                          color="info"
                          sx={{ ml: 2, mt: 0.5, justifyContent: 'flex-start' }}
                        />
                      ))}
                    </Box>
                  ))
                )}
              </Stack>
            </Paper>

            {alreadyTransferred.length > 0 && (
              <Paper variant="outlined" sx={{ p: 1.5, mt: 1 }}>
                <Typography variant="subtitle2" sx={{ mb: 1 }}>
                  Již zkopírované ({alreadyTransferred.length})
                </Typography>
                <Stack spacing={0.5} sx={{ maxHeight: 200, overflowY: 'auto' }}>
                  {alreadyTransferred.map((a) => (
                    <Chip
                      key={a.id}
                      label={`${formatAssignmentCode(a.code)} — ${a.name}`}
                      size="small"
                      color="success"
                      variant="outlined"
                    />
                  ))}
                </Stack>
              </Paper>
            )}
          </Grid>
        </Grid>
      </QueryStateGate>

      {}
      <Dialog open={subDialog !== null} onClose={() => setSubDialog(null)} maxWidth="sm" fullWidth>
        <DialogTitle>Výběr podřízených úkolů</DialogTitle>
        <DialogContent>
          <Typography variant="body2" sx={{ mb: 1 }}>
            Vyberte podřízené úkoly, které chcete přesunout spolu s{' '}
            <strong>{formatAssignmentCode(subDialog?.parent.code)}</strong>:
          </Typography>
          <Stack>
            {subDialog?.subs.map((sub) => (
              <FormControlLabel
                key={sub.id}
                control={
                  <Checkbox
                    size="small"
                    checked={subDialog.selected.has(sub.id)}
                    onChange={(e) => {
                      const next = new Set(subDialog.selected);
                      if (e.target.checked) next.add(sub.id);
                      else next.delete(sub.id);
                      setSubDialog((prev) => prev && { ...prev, selected: next });
                    }}
                  />
                }
                label={`${formatAssignmentCode(sub.code)} — ${sub.name}`}
              />
            ))}
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setSubDialog(null)}>Zrušit</Button>
          <Button variant="contained" onClick={confirmSubDialog}>
            Přidat k přesunu
          </Button>
        </DialogActions>
      </Dialog>
    </PanelShell>
  );
}





export function DepartmentAdminsPanel({ departmentId, notify }: { departmentId: number; notify: Notify }) {
  const queryClient = useQueryClient();
  const [newAdmin, setNewAdmin] = useState<PersonRef | null>(null);
  const [toRemove, setToRemove] = useState<{ guid: string; name: string } | null>(null);

  const departmentQuery = useQuery({
    queryKey: ['departments', 'detail', departmentId],
    queryFn: () => departmentAdminsApi.getDepartment(departmentId),
  });

  const admins = departmentQuery.data?.department.admins ?? [];

  const addAdmin = useMutation({
    mutationFn: () => departmentAdminsApi.addAdmin(departmentId, newAdmin!.guid),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['departments', 'detail', departmentId] });
      queryClient.invalidateQueries({ queryKey: ['departments', 'is-admin'] });
      notify('Administrátor byl přidán.');
      setNewAdmin(null);
    },
  });

  const removeAdmin = useMutation({
    mutationFn: (guid: string) => departmentAdminsApi.removeAdmin(departmentId, guid),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['departments', 'detail', departmentId] });
      queryClient.invalidateQueries({ queryKey: ['departments', 'is-admin'] });
      notify('Administrátor byl odebrán.');
    },
    onSettled: () => setToRemove(null),
  });

  return (
    <PanelShell
      title="Správa administrátorů"
      subtitle="Osoby, které mají přístup ke správě tohoto útvaru."
    >
      <Stack spacing={1} sx={{ mb: 2 }}>
        <Stack direction="row" spacing={1} alignItems="flex-end">
          <Box sx={{ flexGrow: 1 }}>
            <SinglePersonPicker label="Přidat administrátora" value={newAdmin} onChange={setNewAdmin} />
          </Box>
          <Button
            variant="contained"
            size="small"
            sx={{ mb: 0.5 }}
            disabled={newAdmin === null || addAdmin.isPending}
            startIcon={<AddModeratorIcon />}
            onClick={() => addAdmin.mutate()}
          >
            Přidat
          </Button>
        </Stack>
        {addAdmin.isError && <Alert severity="error">{mutationErrorText(addAdmin.error)}</Alert>}
      </Stack>

      <QueryStateGate isPending={departmentQuery.isPending} error={departmentQuery.error}>
        {admins.length === 0 ? (
          <EmptyState message="Útvar zatím nemá žádné administrátory." />
        ) : (
          <TableContainer>
            <Table size="small">
              <TableHead>
                <TableRow>
                  <TableCell width={40}>#</TableCell>
                  <TableCell>Administrátor</TableCell>
                  <TableCell align="right" width={80} />
                </TableRow>
              </TableHead>
              <TableBody>
                {admins.map((admin, i) => (
                  <TableRow key={admin.guid} hover>
                    <TableCell>{i + 1}</TableCell>
                    <TableCell>{admin.displayName}</TableCell>
                    <TableCell align="right">
                      <Tooltip title="Odebrat administrátora">
                        <IconButton
                          size="small"
                          onClick={() => setToRemove({ guid: admin.guid, name: admin.displayName })}
                        >
                          <DeleteOutlineIcon fontSize="small" />
                        </IconButton>
                      </Tooltip>
                    </TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </TableContainer>
        )}
      </QueryStateGate>

      <ConfirmDialog
        open={toRemove !== null}
        title="Odebrat administrátora"
        text={`Opravdu chcete odebrat ${toRemove?.name} z administrátorů útvaru?`}
        confirmLabel="Odebrat"
        confirmColor="error"
        onConfirm={() => toRemove && removeAdmin.mutate(toRemove.guid)}
        onClose={() => setToRemove(null)}
      />
    </PanelShell>
  );
}





export function PanelShell({
  title,
  subtitle,
  onAdd,
  addLabel = 'Přidat',
  headerExtras,
  children,
}: {
  title: string;
  subtitle: string;
  onAdd?: () => void;
  addLabel?: string;
  headerExtras?: React.ReactNode;
  children: React.ReactNode;
}) {
  return (
    <Paper variant="outlined" sx={{ p: 2.5, flexGrow: 1, minWidth: 0 }}>
      <Stack direction="row" alignItems="flex-start" justifyContent="space-between" sx={{ mb: 2 }}>
        <div>
          <Typography variant="h6">{title}</Typography>
          <Typography variant="body2" color="text.secondary">
            {subtitle}
          </Typography>
        </div>
        <Stack direction="row" spacing={1.5} alignItems="center">
          {headerExtras}
          {onAdd && (
            <Button variant="contained" size="small" startIcon={<AddIcon />} onClick={onAdd}>
              {addLabel}
            </Button>
          )}
        </Stack>
      </Stack>
      {children}
    </Paper>
  );
}
