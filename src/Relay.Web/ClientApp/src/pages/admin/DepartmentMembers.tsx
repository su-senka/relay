import { useState } from 'react';
import { Box, Button, Skeleton, Stack, Typography } from '@mui/material';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { departmentAdminsApi, personDepartmentApi, type DepartmentMember } from '../../api/clients/admin';
import type { DepartmentResponse, PersonRef } from '../../api/contracts';
import { ConfirmDialog } from '../../components/ConfirmDialog';
import { EmptyState } from '../../components/EmptyState';
import { SinglePersonPicker } from '../../components/SinglePersonPicker';
import { errorText, quiet } from './common';
import { AdminScroll, type Notify } from './shared';

/**
 * Who is in a department: add someone who is in no department yet, remove a member. People appear
 * here after their first sign-in. Moving someone between departments is a super admin's job; the
 * API says so when a department admin tries.
 */
export function DepartmentMembers({ department, notify }: { department: Pick<DepartmentResponse, 'id' | 'code' | 'abbreviation'>; notify: Notify }) {
  const qc = useQueryClient();
  const [newMember, setNewMember] = useState<PersonRef | null>(null);
  const [confirmRemove, setConfirmRemove] = useState<DepartmentMember | null>(null);
  const label = department.abbreviation || String(department.code);
  const key = ['departments', 'members', department.id];

  const members = useQuery({ queryKey: key, queryFn: () => departmentAdminsApi.members(department.id) });

  const changed = (guid: string) => {
    void qc.invalidateQueries({ queryKey: key });
    void qc.invalidateQueries({ queryKey: ['departments', 'of-user', guid] });
    void qc.invalidateQueries({ queryKey: ['departments', 'detail', department.id] });
  };

  const add = useMutation({
    mutationFn: (person: PersonRef) => personDepartmentApi.set(person.guid, department.id),
    onSuccess: (_r, person) => {
      changed(person.guid);
      setNewMember(null);
      notify(`${person.displayName} is now in ${label}.`);
    },
    onError: (e) => notify.error(errorText(e, 'Could not add the person.')),
  });

  const remove = useMutation({
    mutationFn: (member: DepartmentMember) => personDepartmentApi.set(member.guid, null),
    onSuccess: (_r, member) => {
      changed(member.guid);
      setConfirmRemove(null);
      notify(`${member.displayName} is no longer in ${label}.`);
    },
    onError: (e) => notify.error(errorText(e, 'Could not remove the person.')),
  });

  const list = members.data ?? [];

  return (
    <Box>
      {members.isPending ? (
        <Skeleton width={240} />
      ) : members.error ? (
        <Typography variant="body2" sx={{ color: (t) => t.app.data.danger }}>
          Could not load the members.
        </Typography>
      ) : list.length === 0 ? (
        <EmptyState compact message="Nobody is in this department yet." />
      ) : (
        <AdminScroll fill={false}>
          <Box component="ul" aria-label={`Members of ${label}`} sx={{ listStyle: 'none', m: 0, p: 0 }}>
            {list.map((m) => (
              <Stack
                component="li"
                key={m.guid}
                direction="row"
                spacing={1}
                sx={{
                  alignItems: 'center',
                  py: 0.5
                }}>
                <Box sx={{ minWidth: 0, flexGrow: 1 }}>
                  <Typography variant="body2">
                    {m.displayName}
                    {m.isAdmin && (
                      <Typography
                        component="span"
                        variant="caption"
                        sx={{
                          color: 'text.secondary',
                          ml: 1
                        }}>
                        admin
                      </Typography>
                    )}
                  </Typography>
                  {m.email && (
                    <Typography
                      variant="caption"
                      sx={{
                        color: 'text.secondary',
                        overflowWrap: 'anywhere'
                      }}>
                      {m.email}
                    </Typography>
                  )}
                </Box>
                <Button size="small" color="inherit" onClick={() => setConfirmRemove(m)} disabled={remove.isPending} sx={{ color: 'text.secondary' }}>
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
          <SinglePersonPicker label="Add a person" value={newMember} onChange={setNewMember} />
        </Box>
        <Button sx={quiet} disabled={!newMember || add.isPending} onClick={() => newMember && add.mutate(newMember)}>
          Add
        </Button>
      </Stack>
      <ConfirmDialog
        open={confirmRemove !== null}
        title="Remove from the department?"
        text={
          confirmRemove?.isAdmin
            ? `${confirmRemove.displayName} leaves ${label} and stops administering it. They keep the tasks they are on.`
            : `${confirmRemove?.displayName ?? ''} leaves ${label}. They keep the tasks they are on.`
        }
        confirmLabel="Remove"
        pending={remove.isPending}
        onConfirm={() => confirmRemove && remove.mutate(confirmRemove)}
        onClose={() => setConfirmRemove(null)}
      />
    </Box>
  );
}
