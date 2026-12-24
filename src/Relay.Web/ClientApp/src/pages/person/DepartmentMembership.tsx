import { useState } from 'react';
import { Button, MenuItem, Stack, TextField, Typography } from '@mui/material';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { personDepartmentApi } from '../../api/clients/admin';
import { departmentsApi } from '../../api/clients/departments';
import { useUser } from '../../auth/useUser';
import { Surface } from '../../components/Surface';
import { useToast } from '../../context/toast';
import { errorText, quiet } from '../admin/common';

const NONE = '';

/**
 * Which department the person is in. A super admin picks any department or none. A department admin
 * adds someone with no department to one they administer, or takes a member of theirs out. Anyone
 * else sees nothing here; the department is in the page header already.
 */
export function DepartmentMembership({ guid, name, departmentId }: { guid: string; name: string; departmentId: number | null }) {
  const { data: user } = useUser();
  const toast = useToast();
  const qc = useQueryClient();
  // All departments for a super admin, the ones they administer for anyone else.
  const departments = useQuery({ queryKey: ['departments', 'all'], queryFn: departmentsApi.all, enabled: !!user?.id, staleTime: 5 * 60_000 });
  const [choice, setChoice] = useState<string | null>(null);

  const save = useMutation({
    mutationFn: (id: number | null) => personDepartmentApi.set(guid, id),
    onSuccess: (_r, id) => {
      void qc.invalidateQueries({ queryKey: ['people', guid] });
      void qc.invalidateQueries({ queryKey: ['departments', 'members'] });
      void qc.invalidateQueries({ queryKey: ['departments', 'of-user', guid] });
      setChoice(null);
      const to = departments.data?.find((d) => d.id === id);
      toast(id === null ? `${name} is no longer in a department.` : `${name} is now in ${to?.abbreviation || to?.code || 'the department'}.`);
    },
    onError: (e) => toast.error(errorText(e, 'Could not change the department.')),
  });

  const list = departments.data ?? [];
  const superAdmin = !!user?.isSuperAdmin;
  const administersCurrent = departmentId !== null && list.some((d) => d.id === departmentId);
  const canAdd = departmentId === null && list.length > 0;
  if (!superAdmin && !administersCurrent && !canAdd) return null;

  const saved = departmentId === null ? NONE : String(departmentId);
  const value = choice ?? saved;

  return (
    <Surface title="Department" sx={{ height: 'auto' }}>
      {superAdmin || canAdd ? (
        <Stack
          direction={{ xs: 'column', sm: 'row' }}
          spacing={1}
          sx={{
            alignItems: { xs: 'stretch', sm: 'center' },
            maxWidth: 520
          }}>
          <TextField select size="small" label="Department" value={value} onChange={(e) => setChoice(e.target.value)} sx={{ flex: 1 }}>
            <MenuItem value={NONE}>No department</MenuItem>
            {list.map((d) => (
              <MenuItem key={d.id} value={String(d.id)}>
                {d.code} {d.departmentName || d.abbreviation}
              </MenuItem>
            ))}
          </TextField>
          <Button sx={quiet} disabled={value === saved || save.isPending} onClick={() => save.mutate(value === NONE ? null : Number(value))}>
            Save
          </Button>
        </Stack>
      ) : (
        <Stack direction="row" spacing={2} sx={{
          alignItems: 'center'
        }}>
          <Typography variant="body2" sx={{ flexGrow: 1 }}>
            {name} is in a department you administer.
          </Typography>
          <Button sx={quiet} disabled={save.isPending} onClick={() => save.mutate(null)}>
            Remove from department
          </Button>
        </Stack>
      )}
    </Surface>
  );
}
