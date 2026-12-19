import { useState } from 'react';
import { Alert, Button, TextField } from '@mui/material';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { positionsAdminApi } from '../../api/clients/admin';
import { positionsApi } from '../../api/clients/lookups';
import type { PositionLookup, PersonRef } from '../../api/contracts';
import { ConfirmDialog } from '../../components/ConfirmDialog';
import { FormDialog } from '../../components/FormDialog';
import { SinglePersonPicker } from '../../components/SinglePersonPicker';
import { errorText } from './common';
import { AdminList, AdminRow, PanelShell, type Notify } from './shared';

interface Draft {
  id: number | null;
  abbreviation: string;
  positionName: string;
  manager: PersonRef | null;
}

/** The department's functions (who assigns work, "zadavatel") and the person holding each one. */
export function PositionsPanel({ departmentId, notify }: { departmentId: number; notify: Notify }) {
  const queryClient = useQueryClient();
  const list = useQuery({ queryKey: ['positions', departmentId], queryFn: () => positionsApi.forDepartment(departmentId) });
  const [dialog, setDialog] = useState<Draft | null>(null);
  const [toDelete, setToDelete] = useState<{ id: number; abbreviation: string } | null>(null);

  const save = useMutation({
    mutationFn: (d: Draft) => {
      const request = { abbreviation: d.abbreviation.trim(), positionName: d.positionName.trim(), managerGuid: d.manager?.guid ?? '' };
      return d.id === null ? positionsAdminApi.add({ ...request, departmentId }) : positionsAdminApi.update(d.id, request);
    },
    onSuccess: (_r, d) => {
      void queryClient.invalidateQueries({ queryKey: ['positions', departmentId] });
      notify(d.id === null ? `Position ${d.abbreviation.trim()} added.` : `Position ${d.abbreviation.trim()} updated.`);
      setDialog(null);
    },
  });

  // Ask the server first: a function tasks use can't go, and saying so beats a failed delete.
  const askDelete = useMutation({
    mutationFn: async (fn: { id: number; abbreviation: string }) => ({ fn, used: await positionsAdminApi.hasAssignments(fn.id) }),
    onSuccess: ({ fn, used }) => {
      if (used) {
        notify.error(`Can't delete position ${fn.abbreviation}: tasks are assigned to it.`);
        return;
      }
      setDialog(null);
      setToDelete(fn);
    },
    onError: (e) => notify.error(errorText(e)),
  });

  const remove = useMutation({
    mutationFn: (fn: { id: number; abbreviation: string }) => positionsAdminApi.remove(fn.id),
    onSuccess: (_r, fn) => {
      void queryClient.invalidateQueries({ queryKey: ['positions', departmentId] });
      notify(`Position ${fn.abbreviation} deleted.`);
    },
    onError: (e) => notify.error(errorText(e, "Couldn't delete the position.")),
    onSettled: () => setToDelete(null),
  });

  const editing = dialog && dialog.id !== null ? { id: dialog.id, abbreviation: dialog.abbreviation } : undefined;

  const open = (d: Draft) => {
    save.reset();
    setDialog(d);
  };
  const edit = (mf: PositionLookup) =>
    open({ id: mf.id, abbreviation: mf.abbreviation, positionName: mf.positionName, manager: mf.manager });
  const valid = dialog !== null && dialog.abbreviation.trim() !== '' && dialog.positionName.trim() !== '' && dialog.manager !== null;

  return (
    <PanelShell
      title="Positions"
      subtitle="The department's positions that issue tasks, and who holds them."
      onAdd={() => open({ id: null, abbreviation: '', positionName: '', manager: null })}
      addLabel="Add position"
    >
      <AdminList label="Positions" isPending={list.isPending} error={list.error} empty={list.data?.length === 0 ? 'The department has no positions yet.' : null}>
        {list.data?.map((mf) => (
          <AdminRow
            key={mf.id}
            lead={mf.abbreviation}
            primary={mf.positionName}
            secondary={mf.manager?.displayName ?? 'Vacant'}
            onEdit={() => edit(mf)}
            editLabel={`Edit position ${mf.abbreviation}`}
          />
        ))}
      </AdminList>

      <FormDialog
        open={dialog !== null}
        title={dialog?.id === null ? 'New position' : 'Edit position'}
        submitLabel={dialog?.id === null ? 'Add' : 'Save'}
        submitDisabled={!valid}
        pending={save.isPending}
        onSubmit={() => dialog && save.mutate(dialog)}
        onClose={() => setDialog(null)}
        secondaryAction={
          editing && (
            <Button color="error" onClick={() => askDelete.mutate(editing)} disabled={askDelete.isPending}>
              Delete position
            </Button>
          )
        }
      >
        <TextField
          autoFocus
          fullWidth
          required
          label="Abbreviation"
          helperText="How the position shows on a task, e.g. CFO."
          value={dialog?.abbreviation ?? ''}
          onChange={(e) => setDialog((d) => d && { ...d, abbreviation: e.target.value })}
        />
        <TextField
          fullWidth
          required
          label="Position name"
          value={dialog?.positionName ?? ''}
          onChange={(e) => setDialog((d) => d && { ...d, positionName: e.target.value })}
        />
        <SinglePersonPicker label="Held by" required value={dialog?.manager ?? null} onChange={(manager) => setDialog((d) => d && { ...d, manager })} />
        {save.isError && <Alert severity="error">{errorText(save.error)}</Alert>}
      </FormDialog>

      <ConfirmDialog
        open={toDelete !== null}
        title="Delete position?"
        text={`Position ${toDelete?.abbreviation ?? ''} disappears from the department's positions.`}
        confirmLabel="Delete"
        pending={remove.isPending}
        onConfirm={() => toDelete && remove.mutate(toDelete)}
        onClose={() => setToDelete(null)}
      />
    </PanelShell>
  );
}
