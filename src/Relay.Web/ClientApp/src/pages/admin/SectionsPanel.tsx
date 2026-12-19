import { useState } from 'react';
import { Alert, Button, TextField } from '@mui/material';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { sectionsAdminApi } from '../../api/clients/admin';
import { sectionsLookupApi } from '../../api/clients/lookups';
import { ConfirmDialog } from '../../components/ConfirmDialog';
import { FormDialog } from '../../components/FormDialog';
import { errorText } from './common';
import { AdminList, AdminRow, PanelShell, type Notify } from './shared';

type Section = { id: number; name: string };

/** The department's sections (sections), which assignments are filed under. One in use can't be deleted. */
export function SectionsPanel({ departmentId, notify }: { departmentId: number; notify: Notify }) {
  const queryClient = useQueryClient();
  const list = useQuery({ queryKey: ['sections', departmentId], queryFn: () => sectionsLookupApi.forDepartment(departmentId) });
  const [dialog, setDialog] = useState<{ id: number | null; name: string } | null>(null);
  const [toDelete, setToDelete] = useState<Section | null>(null);

  const invalidate = () => queryClient.invalidateQueries({ queryKey: ['sections', departmentId] });

  const save = useMutation({
    mutationFn: (d: { id: number | null; name: string }) =>
      d.id === null ? sectionsAdminApi.create(d.name.trim(), departmentId) : sectionsAdminApi.update(d.id, d.name.trim()),
    onSuccess: (_r, d) => {
      void invalidate();
      notify(d.id === null ? `Section ${d.name.trim()} added.` : `Section renamed to ${d.name.trim()}.`);
      setDialog(null);
    },
  });

  // Ask the server first: a section with assignments can't go, and saying so beats a failed delete.
  const askDelete = useMutation({
    mutationFn: async (section: Section) => ({ section, used: await sectionsAdminApi.hasAssignments(section.id) }),
    onSuccess: ({ section, used }) => {
      if (used) {
        notify.error(`Can't delete section ${section.name}: tasks are assigned to it.`);
        return;
      }
      setDialog(null);
      setToDelete(section);
    },
    onError: (e) => notify.error(errorText(e)),
  });

  const remove = useMutation({
    mutationFn: (section: Section) => sectionsAdminApi.remove(section.id),
    onSuccess: (_r, section) => {
      void invalidate();
      notify(`Section ${section.name} deleted.`);
    },
    onError: (e) => notify.error(errorText(e, "Couldn't delete the section.")),
    onSettled: () => setToDelete(null),
  });

  const open = (d: { id: number | null; name: string }) => {
    save.reset();
    setDialog(d);
  };
  const editing = dialog && dialog.id !== null ? (list.data ?? []).find((c) => c.id === dialog.id) : undefined;

  return (
    <PanelShell
      title="Sections"
      subtitle="The department's sections that tasks are assigned to."
      onAdd={() => open({ id: null, name: '' })}
      addLabel="Add section"
    >
      <AdminList label="Sections" isPending={list.isPending} error={list.error} empty={list.data?.length === 0 ? 'The department has no sections yet.' : null}>
        {list.data?.map((c) => (
          <AdminRow key={c.id} primary={c.name} onEdit={() => open({ id: c.id, name: c.name })} editLabel={`Edit section ${c.name}`} />
        ))}
      </AdminList>

      <FormDialog
        open={dialog !== null}
        title={dialog?.id === null ? 'New section' : 'Edit section'}
        submitLabel={dialog?.id === null ? 'Add' : 'Rename'}
        submitDisabled={(dialog?.name.trim() ?? '') === ''}
        pending={save.isPending}
        onSubmit={() => dialog && save.mutate(dialog)}
        onClose={() => setDialog(null)}
        secondaryAction={
          editing && (
            <Button color="error" onClick={() => askDelete.mutate({ id: editing.id, name: editing.name })} disabled={askDelete.isPending}>
              Delete section
            </Button>
          )
        }
      >
        <TextField
          autoFocus
          fullWidth
          label="Section name"
          value={dialog?.name ?? ''}
          onChange={(e) => setDialog((d) => d && { ...d, name: e.target.value })}
        />
        {save.isError && <Alert severity="error">{errorText(save.error)}</Alert>}
      </FormDialog>

      <ConfirmDialog
        open={toDelete !== null}
        title="Delete section?"
        text={`Section ${toDelete?.name ?? ''} disappears from the department's sections.`}
        confirmLabel="Delete"
        pending={remove.isPending}
        onConfirm={() => toDelete && remove.mutate(toDelete)}
        onClose={() => setToDelete(null)}
      />
    </PanelShell>
  );
}
