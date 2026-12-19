import { useState } from 'react';
import { Alert, Button, TextField } from '@mui/material';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { categoriesAdminApi } from '../../api/clients/admin';
import { categoriesApi } from '../../api/clients/lookups';
import { ConfirmDialog } from '../../components/ConfirmDialog';
import { FormDialog } from '../../components/FormDialog';
import { errorText } from './common';
import { AdminList, AdminRow, PanelShell, type Notify } from './shared';

/** Categories for the department's assignments. One that any task uses can be renamed but not deleted. */
export function CategoriesPanel({ departmentId, notify }: { departmentId: number; notify: Notify }) {
  const queryClient = useQueryClient();
  const list = useQuery({ queryKey: ['categories', departmentId], queryFn: () => categoriesApi.forDepartment(departmentId) });
  const [dialog, setDialog] = useState<{ id: number | null; name: string } | null>(null);
  const [toDelete, setToDelete] = useState<{ id: number; name: string } | null>(null);

  const save = useMutation({
    mutationFn: (d: { id: number | null; name: string }) =>
      d.id === null ? categoriesAdminApi.add(d.name.trim(), departmentId) : categoriesAdminApi.update(d.id, d.name.trim(), departmentId),
    onSuccess: (_r, d) => {
      void queryClient.invalidateQueries({ queryKey: ['categories', departmentId] });
      notify(d.id === null ? `Category ${d.name.trim()} added.` : `Category renamed to ${d.name.trim()}.`);
      setDialog(null);
    },
  });

  // Ask the server first: a category tasks use can't go, and saying so beats a failed delete.
  const askDelete = useMutation({
    mutationFn: async (category: { id: number; name: string }) => ({ category, used: await categoriesAdminApi.hasAssignments(category.id) }),
    onSuccess: ({ category, used }) => {
      if (used) {
        notify.error(`Can't delete category ${category.name}: tasks are assigned to it.`);
        return;
      }
      setDialog(null);
      setToDelete(category);
    },
    onError: (e) => notify.error(errorText(e)),
  });

  const remove = useMutation({
    mutationFn: (category: { id: number; name: string }) => categoriesAdminApi.remove(category.id),
    onSuccess: (_r, category) => {
      void queryClient.invalidateQueries({ queryKey: ['categories', departmentId] });
      notify(`Category ${category.name} deleted.`);
    },
    onError: (e) => notify.error(errorText(e, "Couldn't delete the category.")),
    onSettled: () => setToDelete(null),
  });

  const editing = dialog && dialog.id !== null ? (list.data ?? []).find((c) => c.id === dialog.id) : undefined;

  const open = (d: { id: number | null; name: string }) => {
    save.reset();
    setDialog(d);
  };

  return (
    <PanelShell
      title="Categories"
      subtitle="How the department groups its tasks. A category no task uses can be deleted."
      onAdd={() => open({ id: null, name: '' })}
      addLabel="Add category"
    >
      <AdminList label="Categories" isPending={list.isPending} error={list.error} empty={list.data?.length === 0 ? 'The department has no categories yet.' : null}>
        {list.data?.map((c) => (
          <AdminRow key={c.id} primary={c.name} onEdit={() => open({ id: c.id, name: c.name })} editLabel={`Edit category ${c.name}`} />
        ))}
      </AdminList>

      <FormDialog
        open={dialog !== null}
        title={dialog?.id === null ? 'New category' : 'Rename category'}
        submitLabel={dialog?.id === null ? 'Add' : 'Rename'}
        submitDisabled={(dialog?.name.trim() ?? '') === ''}
        pending={save.isPending}
        onSubmit={() => dialog && save.mutate(dialog)}
        onClose={() => setDialog(null)}
        secondaryAction={
          editing && (
            <Button color="error" onClick={() => askDelete.mutate({ id: editing.id, name: editing.name })} disabled={askDelete.isPending}>
              Delete category
            </Button>
          )
        }
      >
        <TextField
          autoFocus
          fullWidth
          label="Category name"
          value={dialog?.name ?? ''}
          onChange={(e) => setDialog((d) => d && { ...d, name: e.target.value })}
        />
        {save.isError && <Alert severity="error">{errorText(save.error)}</Alert>}
      </FormDialog>

      <ConfirmDialog
        open={toDelete !== null}
        title="Delete category?"
        text={`Category ${toDelete?.name ?? ''} disappears from the department's categories.`}
        confirmLabel="Delete"
        pending={remove.isPending}
        onConfirm={() => toDelete && remove.mutate(toDelete)}
        onClose={() => setToDelete(null)}
      />
    </PanelShell>
  );
}
