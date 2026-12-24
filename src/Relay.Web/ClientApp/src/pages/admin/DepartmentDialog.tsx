import { useEffect, useState } from 'react';
import { Alert, Box, Button, Link as MuiLink, Skeleton, Stack, TextField, Typography } from '@mui/material';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useUser } from '../../auth/useUser';
import { departmentAdminsApi } from '../../api/clients/admin';
import { departmentsApi } from '../../api/clients/departments';
import type { PersonRef, DepartmentResponse } from '../../api/contracts';
import { FormDialog } from '../../components/FormDialog';
import { SinglePersonPicker } from '../../components/SinglePersonPicker';
import { errorText, quiet } from './common';
import type { Notify } from './shared';

interface Draft {
  departmentName: string;
  abbreviation: string;
  admins: PersonRef[];
}

/**
 * Edit one department: its name, abbreviation and admins. Adding
 * or removing an admin is a draft until "Save", and "Cancel" drops it, as in the Teams dialog.
 * The code is shown but fixed: it is the AD department people sign in with and starts every task number.
 */
export function DepartmentDialog({ department, notify, onClose }: { department: DepartmentResponse | null; notify: Notify; onClose: () => void }) {
  const qc = useQueryClient();
  const { data: user } = useUser();
  const [draft, setDraft] = useState<Draft | null>(null);
  const [newAdmin, setNewAdmin] = useState<PersonRef | null>(null);

  const detail = useQuery({
    queryKey: ['departments', 'detail', department?.id],
    queryFn: () => departmentAdminsApi.getDepartment(department!.id),
    select: (r) => r.department,
    enabled: department !== null,
  });

  // A fresh draft each time the dialog opens, from the department as it is now.
  useEffect(() => {
    if (department === null) {
      setDraft(null);
      setNewAdmin(null);
      return;
    }
    // Name and abbreviation from the list row: the department detail response does not carry the abbreviation.
    if (detail.data)
      setDraft({
        departmentName: department.departmentName,
        abbreviation: department.abbreviation,
        admins: detail.data.admins.map((a) => ({ guid: a.guid, displayName: a.displayName, username: a.username, email: a.email })),
      });
  }, [department, detail.data]);

  const save = useMutation({
    mutationFn: (d: Draft) =>
      departmentsApi.update(department!.id, { departmentName: d.departmentName.trim(), abbreviation: d.abbreviation.trim(), adminGuids: d.admins.map((a) => a.guid) }),
    onSuccess: (_r, d) => {
      void qc.invalidateQueries({ queryKey: ['departments'] });
      notify(`Department ${d.abbreviation.trim()} saved.`);
      onClose();
    },
  });

  const close = () => {
    save.reset();
    onClose();
  };

  const addAdmin = () => {
    if (!newAdmin) return;
    setDraft((d) => d && (d.admins.some((a) => a.guid === newAdmin.guid) ? d : { ...d, admins: [...d.admins, newAdmin] }));
    setNewAdmin(null);
  };

  const valid = draft !== null && draft.departmentName.trim() !== '' && draft.abbreviation.trim() !== '';
  const removesMe = draft !== null && detail.data?.admins.some((a) => a.guid === user?.id) === true && !draft.admins.some((a) => a.guid === user?.id);

  return (
    <FormDialog
      open={department !== null}
      title={`Edit department ${department?.abbreviation || department?.code || ''}`}
      submitDisabled={!valid}
      pending={save.isPending}
      onSubmit={() => draft && save.mutate(draft)}
      onClose={close}
    >
      {detail.error ? (
        <Alert severity="error">Couldn't load the department.</Alert>
      ) : draft === null ? (
        <Box aria-busy="true">
          {[0, 1, 2].map((i) => (
            <Skeleton key={i} height={56} />
          ))}
        </Box>
      ) : (
        <>
          <TextField
            label="Department number"
            value={department?.code ?? ''}
            disabled
            fullWidth
            helperText="The department number can't be changed."
          />
          <TextField
            label="Name"
            required
            fullWidth
            autoFocus
            value={draft.departmentName}
            onChange={(e) => setDraft((d) => d && { ...d, departmentName: e.target.value })}
          />
          <TextField
            label="Abbreviation"
            required
            fullWidth
            helperText="The short name shown in the app, e.g. FIN."
            value={draft.abbreviation}
            onChange={(e) => setDraft((d) => d && { ...d, abbreviation: e.target.value })}
          />

          <Box>
            <Typography variant="subtitle2" component="h3" sx={{ mb: 0.5 }}>
              Admins
            </Typography>
            {draft.admins.length === 0 ? (
              <Typography variant="body2" sx={{
                color: 'text.secondary'
              }}>
                The department has no admin.
              </Typography>
            ) : (
              <Box component="ul" aria-label="Department admins" sx={{ listStyle: 'none', m: 0, p: 0 }}>
                {draft.admins.map((a) => (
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
                          <MuiLink href={`mailto:${a.email}`} color="inherit" underline="hover">
                            {a.email}
                          </MuiLink>
                        </Typography>
                      )}
                    </Box>
                    <Button
                      size="small"
                      color="inherit"
                      aria-label={`Remove admin ${a.displayName}`}
                      onClick={() => setDraft((d) => d && { ...d, admins: d.admins.filter((x) => x.guid !== a.guid) })}
                      sx={{ color: 'text.secondary' }}
                    >
                      Remove
                    </Button>
                  </Stack>
                ))}
              </Box>
            )}
            <Stack
              direction={{ xs: 'column', sm: 'row' }}
              spacing={1}
              sx={{
                alignItems: { xs: 'stretch', sm: 'center' },
                mt: 1.5
              }}>
              <Box sx={{ flex: 1 }}>
                <SinglePersonPicker label="Add admin" value={newAdmin} onChange={setNewAdmin} />
              </Box>
              <Button sx={quiet} disabled={!newAdmin} onClick={addAdmin}>
                Add
              </Button>
            </Stack>
          </Box>
          {removesMe && <Alert severity="warning">You're removing yourself: once saved, you stop administering this department.</Alert>}
          {save.isError && <Alert severity="error">{errorText(save.error, "Couldn't save the department.")}</Alert>}
        </>
      )}
    </FormDialog>
  );
}
