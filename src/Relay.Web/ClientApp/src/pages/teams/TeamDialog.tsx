import { useEffect, useState } from 'react';
import { Alert, Button, Skeleton, TextField } from '@mui/material';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { teamsApi } from '../../api/clients/teams';
import type { PersonRef } from '../../api/contracts';
import { ConfirmDialog } from '../../components/ConfirmDialog';
import { FormDialog } from '../../components/FormDialog';
import { PersonPicker } from '../../components/PersonPicker';
import { useSelectedYear } from '../../context/year';
import { useToast } from '../../context/toast';
import { errorText } from '../admin/common';

/** What the dialog edits: a new team of `departmentId` (`id` null) or an existing one. */
export interface TeamTarget {
  id: number | null;
  departmentId: number;
}

interface Draft {
  name: string;
  description: string;
  members: PersonRef[];
}

const empty: Draft = { name: '', description: '', members: [] };

/**
 * A team, whole: name, description and members, saved at once. Opened
 * from Admin → Teams and from the team's page; deleting is inside it, behind a confirmation.
 * Members may be anyone from the directory, from any department.
 */
export function TeamDialog({
  target,
  onClose,
  onSaved,
  onDeleted,
}: {
  target: TeamTarget | null;
  onClose: () => void;
  onSaved?: (id: number) => void;
  onDeleted?: () => void;
}) {
  const toast = useToast();
  const qc = useQueryClient();
  const { year } = useSelectedYear();
  const [draft, setDraft] = useState<Draft>(empty);
  const [confirmDelete, setConfirmDelete] = useState(false);
  const editingId = target?.id ?? null;

  const existing = useQuery({
    queryKey: ['teams', editingId, year],
    queryFn: () => teamsApi.get(editingId!, year),
    enabled: editingId !== null,
  });

  // A fresh draft each time the dialog opens, from the team as it is now.
  const loaded = editingId === null ? true : existing.data !== undefined;
  useEffect(() => {
    if (target === null) return;
    if (target.id === null) setDraft(empty);
    else if (existing.data)
      setDraft({ name: existing.data.name, description: existing.data.description ?? '', members: existing.data.members.map((m) => m.person) });
  }, [target, existing.data]);

  const refresh = () => void qc.invalidateQueries({ queryKey: ['teams'] });

  const save = useMutation({
    mutationFn: async (d: Draft) => {
      const name = d.name.trim();
      const description = d.description.trim() || null;
      const guids = d.members.map((m) => m.guid);
      if (editingId === null) return (await teamsApi.create(target!.departmentId, name, description, guids)).id;
      await teamsApi.update(editingId, name, description, guids);
      return editingId;
    },
    onSuccess: (id, d) => {
      refresh();
      toast(editingId === null ? `Team ${d.name.trim()} created.` : `Team ${d.name.trim()} saved.`);
      onClose();
      onSaved?.(id);
    },
  });

  const remove = useMutation({
    mutationFn: () => teamsApi.remove(editingId!),
    onSuccess: () => {
      // The deleted team's own page must not refetch into a 404 on the way out.
      qc.removeQueries({ queryKey: ['teams', editingId] });
      refresh();
      toast(`Team ${existing.data?.name ?? ''} deleted.`);
      setConfirmDelete(false);
      onDeleted?.();
    },
    onError: (e) => toast.error(errorText(e, "Couldn't delete the team.")),
  });

  const close = () => {
    save.reset();
    onClose();
  };

  return (
    <>
      <FormDialog
        open={target !== null && !confirmDelete}
        title={editingId === null ? 'New team' : 'Edit team'}
        submitLabel={editingId === null ? 'Create' : 'Save'}
        submitDisabled={!loaded || draft.name.trim() === ''}
        pending={save.isPending}
        onSubmit={() => save.mutate(draft)}
        onClose={close}
        secondaryAction={
          editingId !== null && (
            <Button color="error" onClick={() => setConfirmDelete(true)} disabled={!loaded}>
              Delete team
            </Button>
          )
        }
      >
        {!loaded ? (
          existing.error ? (
            <Alert severity="error">Couldn't load the team.</Alert>
          ) : (
            <>
              <Skeleton variant="rounded" height={56} />
              <Skeleton variant="rounded" height={56} />
            </>
          )
        ) : (
          <>
            <TextField
              autoFocus
              fullWidth
              required
              label="Team name"
              placeholder="e.g. Budget review"
              value={draft.name}
              slotProps={{ htmlInput: { maxLength: 100 } }}
              onChange={(e) => setDraft((d) => ({ ...d, name: e.target.value }))}
            />
            <TextField
              fullWidth
              multiline
              minRows={2}
              label="Description"
              value={draft.description}
              slotProps={{ htmlInput: { maxLength: 500 } }}
              onChange={(e) => setDraft((d) => ({ ...d, description: e.target.value }))}
            />
            <PersonPicker
              label="Members"
              value={draft.members}
              onChange={(members) => setDraft((d) => ({ ...d, members }))}
              helperText="Anyone in the directory, other departments too. A team grants no permissions."
            />
          </>
        )}
        {save.isError && <Alert severity="error">{errorText(save.error)}</Alert>}
      </FormDialog>

      <ConfirmDialog
        open={confirmDelete}
        title="Delete team?"
        text={`Team ${existing.data?.name ?? ''} disappears from the filters and the task menus. Tasks its members were added to stay as they are.`}
        confirmLabel="Delete"
        pending={remove.isPending}
        onConfirm={() => remove.mutate()}
        onClose={() => setConfirmDelete(false)}
      />
    </>
  );
}
