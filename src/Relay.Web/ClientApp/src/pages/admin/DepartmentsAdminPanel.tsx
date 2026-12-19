import { useState } from 'react';
import { Box, Skeleton, TextField, Typography } from '@mui/material';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { departmentsApi } from '../../api/clients/departments';
import type { DepartmentResponse } from '../../api/contracts';
import { EmptyState } from '../../components/EmptyState';
import { FormDialog } from '../../components/FormDialog';
import { SearchField } from '../../components/SearchField';
import { errorText } from './common';
import { AdminRow, AdminScroll, PanelShell, type Notify } from './shared';
import { DepartmentDialog } from './DepartmentDialog';


/** Every department in the app (super-admins only): create a department, and edit one, its admins included, in a dialog. */
export function DepartmentsAdminPanel({ notify }: { notify: Notify }) {
  const qc = useQueryClient();
  const [filter, setFilter] = useState('');
  const [createOpen, setCreateOpen] = useState(false);
  const [editing, setEditing] = useState<DepartmentResponse | null>(null);
  const [code, setCode] = useState('');
  const [departmentName, setDepartmentName] = useState('');
  const [abbreviation, setAbbreviation] = useState('');

  const departments = useQuery({
    queryKey: ['departments', 'all'],
    queryFn: departmentsApi.all,
    staleTime: 5 * 60_000,
  });

  const create = useMutation({
    mutationFn: () => departmentsApi.create({ code: parseInt(code, 10), departmentName: departmentName.trim(), abbreviation: abbreviation.trim() }),
    onSuccess: () => {
      void qc.invalidateQueries({ queryKey: ['departments'] });
      notify(`Department ${abbreviation.trim()} created.`);
      close();
    },
    onError: (e) => notify.error(errorText(e, "Couldn't create the department.")),
  });

  function close() {
    setCreateOpen(false);
    setCode('');
    setDepartmentName('');
    setAbbreviation('');
  }

  const codeError = code !== '' && !/^\d{4}$/.test(code);
  const createValid = /^\d{4}$/.test(code) && departmentName.trim() !== '' && abbreviation.trim() !== '';

  const lower = filter.trim().toLowerCase();
  const filtered = (departments.data ?? []).filter(
    (u) =>
      !lower ||
      String(u.code).includes(lower) ||
      u.departmentName.toLowerCase().includes(lower) ||
      u.abbreviation.toLowerCase().includes(lower),
  );

  return (
    <PanelShell
      title="Departments"
      subtitle="The departments in the app. Edit the name, abbreviation and admins."
      onAdd={() => setCreateOpen(true)}
      addLabel="Add department"
      headerExtras={<SearchField label="Search departments" placeholder="Number, abbreviation or name" value={filter} onChange={setFilter} />}
    >
      <Box sx={{ mx: -2.5, mb: -2.5, borderTop: 1, borderColor: 'divider' }}>
        {departments.isPending ? (
          <Box sx={{ px: 2.5, py: 1.5 }}>
            {[0, 1, 2].map((i) => (
              <Skeleton key={i} height={32} />
            ))}
          </Box>
        ) : departments.error ? (
          <Box sx={{ px: 2.5, py: 1.5 }}>
            <Typography variant="body2" sx={{ color: (t) => t.app.data.danger }}>
              Couldn't load the departments.
            </Typography>
          </Box>
        ) : filtered.length === 0 ? (
          <Box sx={{ px: 2.5, py: 1 }}>
            <EmptyState compact message={lower ? 'No department matches the search.' : 'There are no departments yet.'} />
          </Box>
        ) : (
          <AdminScroll>
            <Box component="ul" aria-label="Departments" sx={{ m: 0, p: 0, '& > li + li': { borderTop: 1, borderColor: 'divider' } }}>
              {filtered.map((u) => (
                <AdminRow
                  key={u.id}
                  lead={u.code}
                  primary={u.departmentName || '–'}
                  secondary={u.abbreviation}
                  onEdit={() => setEditing(u)}
                  editLabel={`Edit department ${u.abbreviation || u.code}`}
                />
              ))}
            </Box>
          </AdminScroll>
        )}
      </Box>
      <DepartmentDialog department={editing} notify={notify} onClose={() => setEditing(null)} />
      <FormDialog
        open={createOpen}
        title="Add department"
        submitLabel="Create department"
        submitDisabled={!createValid}
        pending={create.isPending}
        onSubmit={() => create.mutate()}
        onClose={close}
      >
        <TextField
          label="Department number"
          value={code}
          onChange={(e) => setCode(e.target.value.replace(/\D/g, ''))}
          error={codeError}
          helperText={codeError ? 'A department number has four digits.' : 'Four digits, e.g. 1000.'}
          slotProps={{ htmlInput: { maxLength: 4, inputMode: 'numeric' } }}
          required
          fullWidth
          autoFocus
        />
        <TextField label="Name" value={departmentName} onChange={(e) => setDepartmentName(e.target.value)} required fullWidth />
        <TextField
          label="Abbreviation"
          value={abbreviation}
          onChange={(e) => setAbbreviation(e.target.value)}
          helperText="The short name shown in the app, e.g. FIN."
          required
          fullWidth
        />
      </FormDialog>
    </PanelShell>
  );
}
