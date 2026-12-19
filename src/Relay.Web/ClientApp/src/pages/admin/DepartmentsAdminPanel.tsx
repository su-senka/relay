import { useState } from 'react';
import DeleteIcon from '@mui/icons-material/Delete';
import ExpandMoreIcon from '@mui/icons-material/ExpandMore';
import PersonAddIcon from '@mui/icons-material/PersonAdd';
import SearchIcon from '@mui/icons-material/Search';
import {
  Accordion,
  AccordionDetails,
  AccordionSummary,
  Box,
  Button,
  CircularProgress,
  IconButton,
  InputAdornment,
  Stack,
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableRow,
  TextField,
  Tooltip,
  Typography,
} from '@mui/material';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { departmentAdminsApi } from '../../api/clients/admin';
import { departmentsApi } from '../../api/clients/departments';
import type { PersonRef, DepartmentAdmin, DepartmentResponse } from '../../api/contracts';
import { ConfirmDialog } from '../../components/ConfirmDialog';
import { FormDialog } from '../../components/FormDialog';
import { SinglePersonPicker } from '../../components/SinglePersonPicker';
import { PanelShell, type Notify } from './departmentPanels';

function DepartmentAccordionItem({ department }: { department: DepartmentResponse }) {
  const qc = useQueryClient();
  const [expanded, setExpanded] = useState(false);
  const [newAdmin, setNewAdmin] = useState<PersonRef | null>(null);
  const [confirmRemove, setConfirmRemove] = useState<DepartmentAdmin | null>(null);

  const detailQuery = useQuery({
    queryKey: ['departments', 'detail', department.id],
    queryFn: () => departmentAdminsApi.getDepartment(department.id),
    enabled: expanded,
    select: (r) => r.department,
  });

  const addMutation = useMutation({
    mutationFn: (guid: string) => departmentAdminsApi.addAdmin(department.id, guid),
    onSuccess: () => {
      void qc.invalidateQueries({ queryKey: ['departments', 'detail', department.id] });
      setNewAdmin(null);
    },
  });

  const removeMutation = useMutation({
    mutationFn: (guid: string) => departmentAdminsApi.removeAdmin(department.id, guid),
    onSuccess: () => {
      void qc.invalidateQueries({ queryKey: ['departments', 'detail', department.id] });
      setConfirmRemove(null);
    },
  });

  const admins = detailQuery.data?.admins ?? [];

  return (
    <>
      <Accordion
        expanded={expanded}
        onChange={(_, v) => setExpanded(v)}
        disableGutters
        elevation={0}
        sx={{ border: '1px solid', borderColor: 'divider', '&:not(:last-child)': { mb: '1px' } }}
      >
        <AccordionSummary expandIcon={<ExpandMoreIcon />}>
          <Typography variant="body2" sx={{ width: 72, flexShrink: 0, fontWeight: 600 }}>
            {department.code}
          </Typography>
          <Typography variant="body2" sx={{ width: 120, flexShrink: 0, color: 'text.secondary' }}>
            {department.abbreviation}
          </Typography>
          <Typography variant="body2">{department.departmentName}</Typography>
        </AccordionSummary>
        <AccordionDetails sx={{ pt: 1 }}>
          {detailQuery.isLoading ? (
            <CircularProgress size={24} />
          ) : (
            <Stack spacing={2}>
              <Table size="small">
                <TableHead>
                  <TableRow>
                    <TableCell>Jméno</TableCell>
                    <TableCell>E-mail</TableCell>
                    <TableCell sx={{ width: 48 }} />
                  </TableRow>
                </TableHead>
                <TableBody>
                  {admins.length === 0 ? (
                    <TableRow>
                      <TableCell colSpan={3}>
                        <Typography variant="body2" color="text.secondary">
                          Žádní administrátoři
                        </Typography>
                      </TableCell>
                    </TableRow>
                  ) : (
                    admins.map((a) => (
                      <TableRow key={a.guid}>
                        <TableCell>{a.displayName}</TableCell>
                        <TableCell>{a.email}</TableCell>
                        <TableCell padding="none">
                          <Tooltip title="Odebrat">
                            <IconButton
                              size="small"
                              color="error"
                              onClick={() => setConfirmRemove(a)}
                              disabled={removeMutation.isPending}
                            >
                              <DeleteIcon fontSize="small" />
                            </IconButton>
                          </Tooltip>
                        </TableCell>
                      </TableRow>
                    ))
                  )}
                </TableBody>
              </Table>
              <Stack direction="row" spacing={1} alignItems="center" sx={{ maxWidth: 480 }}>
                <Box sx={{ flex: 1 }}>
                  <SinglePersonPicker label="Přidat admina" value={newAdmin} onChange={setNewAdmin} />
                </Box>
                <Button
                  variant="outlined"
                  startIcon={<PersonAddIcon />}
                  disabled={!newAdmin || addMutation.isPending}
                  onClick={() => newAdmin && addMutation.mutate(newAdmin.guid)}
                >
                  Přidat
                </Button>
              </Stack>
            </Stack>
          )}
        </AccordionDetails>
      </Accordion>
      <ConfirmDialog
        open={confirmRemove !== null}
        title="Odebrat admina"
        text={`Odebrat ${confirmRemove?.displayName ?? ''} z administrátorů útvaru ${department.code}?`}
        confirmLabel="Odebrat"
        confirmColor="error"
        onConfirm={() => confirmRemove && removeMutation.mutate(confirmRemove.guid)}
        onClose={() => setConfirmRemove(null)}
      />
    </>
  );
}


export function DepartmentsAdminPanel({ notify }: { notify: Notify }) {
  const qc = useQueryClient();
  const [filter, setFilter] = useState('');
  const [createOpen, setCreateOpen] = useState(false);
  const [code, setCode] = useState('');
  const [departmentName, setDepartmentName] = useState('');
  const [abbreviation, setAbbreviation] = useState('');

  const departmentsQuery = useQuery({
    queryKey: ['departments', 'all'],
    queryFn: departmentsApi.searchAll,
    staleTime: 5 * 60_000,
  });

  const createMutation = useMutation({
    mutationFn: () => departmentsApi.create({ code: parseInt(code, 10), departmentName, abbreviation }),
    onSuccess: () => {
      void qc.invalidateQueries({ queryKey: ['departments'] });
      notify('Útvar byl vytvořen.');
      setCreateOpen(false);
      resetForm();
    },
  });

  function resetForm() {
    setCode('');
    setDepartmentName('');
    setAbbreviation('');
  }

  const codeError = code !== '' && !/^\d{4}$/.test(code);
  const createValid =
    !codeError && /^\d{4}$/.test(code) && departmentName.trim() !== '' && abbreviation.trim() !== '';

  const lower = filter.toLowerCase();
  const filtered = (departmentsQuery.data ?? []).filter(
    (u) =>
      !filter ||
      String(u.code).includes(filter) ||
      u.departmentName.toLowerCase().includes(lower) ||
      u.abbreviation.toLowerCase().includes(lower),
  );

  return (
    <PanelShell
      title="Útvary"
      subtitle="Všechny útvary v aplikaci — vytváření útvarů a správa jejich administrátorů."
      onAdd={() => setCreateOpen(true)}
      addLabel="Přidat útvar"
      headerExtras={
        <TextField
          label="Filtr útvarů"
          value={filter}
          onChange={(e) => setFilter(e.target.value)}
          size="small"
          sx={{ width: 220 }}
          InputProps={{
            startAdornment: (
              <InputAdornment position="start">
                <SearchIcon fontSize="small" />
              </InputAdornment>
            ),
          }}
        />
      }
    >
      {departmentsQuery.isLoading ? (
        <CircularProgress />
      ) : (
        <Box>
          {filtered.map((u) => (
            <DepartmentAccordionItem key={u.id} department={u} />
          ))}
          {filtered.length === 0 && (
            <Typography color="text.secondary">Žádné útvary neodpovídají filtru.</Typography>
          )}
        </Box>
      )}
      <FormDialog
        open={createOpen}
        title="Přidat útvar"
        submitLabel="Vytvořit"
        submitDisabled={!createValid}
        pending={createMutation.isPending}
        onSubmit={() => createMutation.mutate()}
        onClose={() => {
          setCreateOpen(false);
          resetForm();
        }}
      >
        <TextField
          label="Kód útvaru"
          value={code}
          onChange={(e) => setCode(e.target.value)}
          error={codeError}
          helperText={codeError ? 'Kód musí být čtyřciferné číslo.' : ''}
          inputProps={{ maxLength: 4 }}
          required
          fullWidth
          autoFocus
        />
        <TextField
          label="Název"
          value={departmentName}
          onChange={(e) => setDepartmentName(e.target.value)}
          required
          fullWidth
        />
        <TextField
          label="Zkratka"
          value={abbreviation}
          onChange={(e) => setAbbreviation(e.target.value)}
          required
          fullWidth
        />
      </FormDialog>
    </PanelShell>
  );
}
