import { useState } from 'react';
import { Alert, Button, TextField } from '@mui/material';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useUser } from '../../auth/useUser';
import { reservationsApi } from '../../api/clients/admin';
import type { PersonRef, ReservationItem } from '../../api/contracts';
import { ConfirmDialog } from '../../components/ConfirmDialog';
import { FormDialog } from '../../components/FormDialog';
import { SegmentedControl } from '../../components/SegmentedControl';
import { SinglePersonPicker } from '../../components/SinglePersonPicker';
import { currentYear } from '../../lib/format';
import { errorText } from './common';
import { AdminList, AdminRow, PanelShell, type Notify } from './shared';

interface Draft {
  /** Null for a new reservation; the reservation being edited otherwise. */
  editing: ReservationItem | null;
  number: string;
  owner: PersonRef | null;
  note: string;
}

const pad = (n: number) => String(n).padStart(3, '0');

/**
 * Top-level assignment numbers held back for a year. A free one opens to change its owner or note,
 * or to be cancelled; one an assignment already took opens read-only and
 * says which assignment.
 */
export function ReservationsPanel({ departmentId, notify }: { departmentId: number; notify: Notify }) {
  const queryClient = useQueryClient();
  const { data: user } = useUser();
  const [year, setYear] = useState(currentYear);
  const [dialog, setDialog] = useState<Draft | null>(null);
  const [toRelease, setToRelease] = useState<ReservationItem | null>(null);

  const list = useQuery({ queryKey: ['reservations', departmentId, year], queryFn: () => reservationsApi.list(departmentId, year) });
  const invalidate = () => queryClient.invalidateQueries({ queryKey: ['reservations', departmentId, year] });

  const create = useMutation({
    mutationFn: (d: Draft) =>
      reservationsApi.create({ reservedNumber: Number(d.number), departmentId, assignment: null, owner: d.owner!.guid, note: d.note.trim(), year }),
    onSuccess: (_r, d) => {
      void invalidate();
      notify(`Number ${pad(Number(d.number))} is reserved for ${year}.`);
      setDialog(null);
    },
  });

  const update = useMutation({
    mutationFn: (d: Draft) => reservationsApi.update(d.editing!.guid, { ownerGuid: d.owner!.guid, note: d.note.trim() }),
    onSuccess: (_r, d) => {
      void invalidate();
      notify(`Reservation of ${pad(d.editing!.number)} updated.`);
      setDialog(null);
    },
  });

  const release = useMutation({
    mutationFn: (r: ReservationItem) => reservationsApi.remove(r.guid),
    onSuccess: (_r, r) => {
      void invalidate();
      notify(`Reservation of ${pad(r.number)} canceled.`);
    },
    onError: (e) => notify.error(errorText(e, "Couldn't cancel the reservation.")),
    onSettled: () => setToRelease(null),
  });

  const me: PersonRef | null = user?.id ? { guid: user.id, displayName: user.name ?? '', username: '', email: '' } : null;
  const numberValid = /^\d{1,3}$/.test(dialog?.number ?? '') && Number(dialog?.number) > 0;
  const editing = dialog?.editing ?? null;
  const used = editing !== null && editing.assignmentId !== null;
  const save = editing ? update : create;
  const openEdit = (r: ReservationItem) => {
    update.reset();
    setDialog({ editing: r, number: String(r.number), owner: r.owner, note: r.note });
  };
  const rows = list.data ?? [];

  return (
    <PanelShell
      title="Number reservations"
      subtitle="Top-level task numbers held for a year."
      onAdd={() => {
        create.reset();
        setDialog({ editing: null, number: '', owner: me, note: '' });
      }}
      addLabel="Reserve number"
      headerExtras={
        <SegmentedControl
          label="Year"
          value={year}
          onChange={setYear}
          segments={[currentYear, currentYear + 1].map((y) => ({ value: y, label: String(y) }))}
        />
      }
    >
      <AdminList label={`Reservations for ${year}`} isPending={list.isPending} error={list.error} empty={rows.length === 0 ? `No number is reserved for ${year}.` : null}>
        {rows.map((r) => (
          <AdminRow
            key={r.guid}
            lead={pad(r.number)}
            primary={r.owner.displayName}
            secondary={[r.assignmentId !== null ? (r.assignmentName ? `Used: ${r.assignmentName}` : 'Used') : 'Free', r.note].filter(Boolean).join(' · ')}
            onEdit={() => openEdit(r)}
            editLabel={`Edit reservation of ${pad(r.number)}`}
          />
        ))}
      </AdminList>

      <FormDialog
        open={dialog !== null}
        title={editing ? `Reservation of ${pad(editing.number)} for ${year}` : `Reserve a number for ${year}`}
        submitLabel={editing ? 'Save' : 'Reserve'}
        cancelLabel={editing ? 'Close' : 'Cancel'}
        submitDisabled={used || (!editing && !numberValid) || dialog?.owner === null}
        pending={save.isPending}
        onSubmit={() => dialog && save.mutate(dialog)}
        onClose={() => setDialog(null)}
        secondaryAction={
          editing &&
          !used && (
            <Button
              color="error"
              onClick={() => {
                setDialog(null);
                setToRelease(editing);
              }}
            >
              Cancel reservation
            </Button>
          )
        }
      >
        {used && <Alert severity="info">
            {editing.assignmentName
              ? `Task ${editing.assignmentName} already uses the number, so the reservation can't change.`
              : 'Another task already uses the number, so the reservation can\'t change.'}
          </Alert>}
        <TextField
          autoFocus={!editing}
          fullWidth
          required
          disabled={editing !== null}
          label="Number"
          helperText={editing ? "The number can't change. Cancel the reservation and reserve another." : '1 to 999.'}
          value={dialog?.number ?? ''}
          onChange={(e) => setDialog((d) => d && { ...d, number: e.target.value.replace(/\D/g, '').slice(0, 3) })}
          slotProps={{ htmlInput: { inputMode: 'numeric' } }}
        />
        {used ? (
          <TextField fullWidth disabled label="For whom" value={dialog?.owner?.displayName ?? ''} />
        ) : (
          <SinglePersonPicker label="For whom" required value={dialog?.owner ?? null} onChange={(owner) => setDialog((d) => d && { ...d, owner })} />
        )}
        <TextField fullWidth disabled={used} label="Note" value={dialog?.note ?? ''} onChange={(e) => setDialog((d) => d && { ...d, note: e.target.value })} />
        {save.isError && <Alert severity="error">{errorText(save.error)}</Alert>}
      </FormDialog>

      <ConfirmDialog
        open={toRelease !== null}
        title="Cancel reservation?"
        text={`Number ${toRelease ? pad(toRelease.number) : ''} will be free again for ${year}.`}
        confirmLabel="Cancel reservation"
        cancelLabel="Keep"
        pending={release.isPending}
        onConfirm={() => toRelease && release.mutate(toRelease)}
        onClose={() => setToRelease(null)}
      />
    </PanelShell>
  );
}
