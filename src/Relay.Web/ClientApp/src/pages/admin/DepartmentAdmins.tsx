import { useState } from 'react';
import { Box, Button, Skeleton, Stack, Typography } from '@mui/material';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useUser } from '../../auth/useUser';
import { departmentAdminsApi } from '../../api/clients/admin';
import type { PersonRef, DepartmentAdmin, DepartmentResponse } from '../../api/contracts';
import { ConfirmDialog } from '../../components/ConfirmDialog';
import { EmptyState } from '../../components/EmptyState';
import { SinglePersonPicker } from '../../components/SinglePersonPicker';
import { errorText, quiet } from './common';
import { AdminScroll, type Notify } from './shared';

/**
 * A department's administrators: who they are, add one, remove one. Shown inside a department's row in Departments
 * (`inset`) and as the Department admins panel. Removing yourself says what it costs you.
 */
export function DepartmentAdmins({ department, notify, inset = false }: { department: Pick<DepartmentResponse, 'id' | 'code' | 'abbreviation'>; notify: Notify; inset?: boolean }) {
  const { data: user } = useUser();
  const qc = useQueryClient();
  const [newAdmin, setNewAdmin] = useState<PersonRef | null>(null);
  const [confirmRemove, setConfirmRemove] = useState<DepartmentAdmin | null>(null);
  const label = department.abbreviation || String(department.code);

  const detail = useQuery({
    queryKey: ['departments', 'detail', department.id],
    queryFn: () => departmentAdminsApi.getDepartment(department.id),
    select: (r) => r.department,
  });

  const add = useMutation({
    mutationFn: (person: PersonRef) => departmentAdminsApi.addAdmin(department.id, person.guid),
    onSuccess: (_r, person) => {
      void qc.invalidateQueries({ queryKey: ['departments', 'detail', department.id] });
      void qc.invalidateQueries({ queryKey: ['departments', 'is-admin'] });
      setNewAdmin(null);
      notify(`${person.displayName} is now an admin of ${label}.`);
    },
    onError: (e) => notify.error(errorText(e, "Couldn't add the admin.")),
  });

  const remove = useMutation({
    mutationFn: (admin: DepartmentAdmin) => departmentAdminsApi.removeAdmin(department.id, admin.guid),
    onSuccess: (_r, admin) => {
      void qc.invalidateQueries({ queryKey: ['departments', 'detail', department.id] });
      void qc.invalidateQueries({ queryKey: ['departments', 'is-admin'] });
      setConfirmRemove(null);
      notify(`${admin.displayName} is no longer an admin of ${label}.`);
    },
    onError: (e) => notify.error(errorText(e, "Couldn't remove the admin.")),
  });

  const admins = detail.data?.admins ?? [];

  return (
    <Box sx={inset ? { pl: { xs: 2, sm: 5 }, pr: 2, pt: 1, pb: 2 } : undefined}>
      {inset && (
        <Typography
          variant="caption"
          component="h3"
          sx={{
            color: 'text.secondary',
            display: 'block',
            mb: 0.5
          }}>
          Department admins
        </Typography>
      )}
      {detail.isPending ? (
        <Skeleton width={240} />
      ) : detail.error ? (
        <Typography variant="body2" sx={{ color: (t) => t.app.data.danger }}>
          Couldn't load the admins.
        </Typography>
      ) : admins.length === 0 ? (
        <EmptyState compact message="The department has no admin." />
      ) : (
        // The add field follows the list, so it stops at twelve rows rather than at the window.
        <AdminScroll fill={false}>
          <Box component="ul" aria-label={`Admins of ${label}`} sx={{ listStyle: 'none', m: 0, p: 0 }}>
            {admins.map((a) => (
              <Stack
                component="li"
                key={a.guid}
                direction="row"
                spacing={1}
                sx={{
                  alignItems: 'center',
                  py: 0.5
                }}>
                <Box sx={{ minWidth: 0, flexGrow: 1 }}>
                  <Typography variant="body2">{a.displayName}</Typography>
                  {a.email && (
                    <Typography
                      variant="caption"
                      sx={{
                        color: 'text.secondary',
                        overflowWrap: 'anywhere'
                      }}>
                      {a.email}
                    </Typography>
                  )}
                </Box>
                <Button size="small" color="inherit" onClick={() => setConfirmRemove(a)} disabled={remove.isPending} sx={{ color: 'text.secondary' }}>
                  Remove
                </Button>
              </Stack>
            ))}
          </Box>
        </AdminScroll>
      )}
      <Stack
        direction={{ xs: 'column', sm: 'row' }}
        spacing={1}
        sx={{
          alignItems: { xs: 'stretch', sm: 'center' },
          mt: 1.5,
          maxWidth: 520
        }}>
        <Box sx={{ flex: 1 }}>
          <SinglePersonPicker label="Add admin" value={newAdmin} onChange={setNewAdmin} />
        </Box>
        <Button sx={quiet} disabled={!newAdmin || add.isPending} onClick={() => newAdmin && add.mutate(newAdmin)}>
          Add
        </Button>
      </Stack>
      <ConfirmDialog
        open={confirmRemove !== null}
        title="Remove admin?"
        text={
          confirmRemove?.guid === user?.id
            ? `You'll stop administering ${label} and lose access to its admin pages.`
            : `${confirmRemove?.displayName ?? ''} will stop administering ${label}.`
        }
        confirmLabel="Remove"
        pending={remove.isPending}
        onConfirm={() => confirmRemove && remove.mutate(confirmRemove)}
        onClose={() => setConfirmRemove(null)}
      />
    </Box>
  );
}
