import { useEffect, useState } from 'react';
import { useLocation, useNavigate, useSearchParams } from 'react-router';
import {
  Button,
  Checkbox,
  FormControl,
  Grid,
  InputLabel,
  LinearProgress,
  MenuItem,
  OutlinedInput,
  Paper,
  Select,
  Snackbar,
  Stack,
  Table,
  TableBody,
  TableCell,
  TableContainer,
  TableHead,
  TablePagination,
  TableRow,
  TextField,
} from '@mui/material';
import DownloadIcon from '@mui/icons-material/Download';
import FilterAltOffIcon from '@mui/icons-material/FilterAltOff';
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { assignmentsApi } from '../api/clients/assignments';
import { saveBlob } from '../api/http';
import { categoriesApi, sectionsLookupApi, tagsApi } from '../api/clients/lookups';
import { AssignmentParticipation, AssignmentStateFilter } from '../api/contracts';
import { PriorityChip, StateChip } from '../components/AssignmentChips';
import { BulkActionBar } from '../components/BulkActionBar';
import { ConfirmDialog } from '../components/ConfirmDialog';
import { EmptyState } from '../components/EmptyState';
import { PageHeader } from '../components/PageHeader';
import { ParticipationCard } from '../components/ParticipationCard';
import { QueryStateGate } from '../components/QueryStateGate';
import { useChosenDepartment } from '../context/department';
import { useDebouncedValue } from '../hooks/useDebouncedValue';
import { useRowSelection } from '../hooks/useRowSelection';
import { useSelectedYear, yearOptions } from '../context/year';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { formatAssignmentCode, formatDate, formatPeople, priorityLabels, stateLabels } from '../lib/format';
import { generateCsvBlob } from '../lib/csv';
import { countsFor, participationCards } from '../lib/participation';

const stateFilterLabels: Record<AssignmentStateFilter, string> = {
  [AssignmentStateFilter.Ongoing]: 'Probíhá',
  [AssignmentStateFilter.Completed]: 'Splněno',
  [AssignmentStateFilter.Canceled]: 'Zrušeno',
  [AssignmentStateFilter.InReview]: 'Ke kontrole',
  [AssignmentStateFilter.Overdue]: 'Po termínu',
};


export function PersonalPage() {
  const navigate = useNavigate();
  const location = useLocation();
  const [searchParams, setSearchParams] = useSearchParams();
  useDocumentTitle('Osobní zobrazení');
  const { data: department } = useChosenDepartment();
  const { year, setYear } = useSelectedYear();

  
  
  
  const initialParticipation =
    (location.state as { participation?: AssignmentParticipation | null } | null)?.participation ?? null;
  useEffect(() => {
    if (initialParticipation !== null && !searchParams.has('part')) {
      setSearchParams(
        (prev) => {
          const next = new URLSearchParams(prev);
          next.set('part', String(initialParticipation));
          return next;
        },
        { replace: true },
      );
    }
    
    
  }, []);

  
  const participation: AssignmentParticipation | null =
    searchParams.get('part') !== null ? (Number(searchParams.get('part')) as AssignmentParticipation) : null;
  const states = searchParams.get('s')
    ? (searchParams.get('s')!.split(',').map(Number) as AssignmentStateFilter[])
    : [];
  const categoryIds = searchParams.get('cat')
    ? searchParams.get('cat')!.split(',').map(Number).filter(Boolean)
    : [];
  const sectionIds = searchParams.get('ctr')
    ? searchParams.get('ctr')!.split(',').map(Number).filter(Boolean)
    : [];
  const tagIds = searchParams.get('tg')
    ? searchParams.get('tg')!.split(',').map(Number).filter(Boolean)
    : [];
  const page = Math.max(0, Number(searchParams.get('p') ?? '0'));
  const pageSize = [10, 25, 50].includes(Number(searchParams.get('ps') ?? '25'))
    ? Number(searchParams.get('ps') ?? '25')
    : 25;

  
  const [nameInput, setNameInput] = useState(() => searchParams.get('n') ?? '');
  const [codeInput, setCodeInput] = useState(() => searchParams.get('c') ?? '');
  const debouncedName = useDebouncedValue(nameInput, 400);
  const debouncedCode = useDebouncedValue(codeInput, 400);

  
  const patchParams = (updates: Record<string, string | null>) => {
    setSearchParams(
      (prev) => {
        const next = new URLSearchParams(prev);
        for (const [key, val] of Object.entries(updates)) {
          if (val === null || val === '') next.delete(key);
          else next.set(key, val);
        }
        next.delete('p');
        return next;
      },
      { replace: true },
    );
  };

  useEffect(() => {
    setSearchParams(
      (prev) => {
        const next = new URLSearchParams(prev);
        if (debouncedName) next.set('n', debouncedName);
        else next.delete('n');
        next.delete('p');
        return next;
      },
      { replace: true },
    );
  }, [debouncedName, setSearchParams]);

  useEffect(() => {
    setSearchParams(
      (prev) => {
        const next = new URLSearchParams(prev);
        if (debouncedCode) next.set('c', debouncedCode);
        else next.delete('c');
        next.delete('p');
        return next;
      },
      { replace: true },
    );
  }, [debouncedCode, setSearchParams]);

  
  useEffect(() => {
    setSearchParams(
      (prev) => {
        const next = new URLSearchParams(prev);
        next.delete('p');
        return next;
      },
      { replace: true },
    );
  }, [year, setSearchParams]);

  const counts = useQuery({
    queryKey: ['assignments', 'personal-counts'],
    queryFn: assignmentsApi.personalCounts,
  });

  const categoriesQuery = useQuery({
    queryKey: ['categories', department?.id],
    queryFn: () => categoriesApi.forDepartment(department!.id),
    enabled: department !== undefined,
    staleTime: 5 * 60_000,
  });

  const sectionsQuery = useQuery({
    queryKey: ['sections', department?.id],
    queryFn: () => sectionsLookupApi.forDepartment(department!.id),
    enabled: department !== undefined,
    staleTime: 5 * 60_000,
  });

  const tagsQuery = useQuery({
    queryKey: ['tags'],
    queryFn: tagsApi.all,
    staleTime: 5 * 60_000,
  });

  const list = useQuery({
    queryKey: [
      'assignments',
      'personal',
      participation,
      year,
      states,
      categoryIds,
      sectionIds,
      tagIds,
      debouncedName,
      debouncedCode,
      page,
      pageSize,
    ],
    queryFn: () =>
      assignmentsApi.personalList({
        yearFilter: year,
        codeSearchValue: debouncedCode,
        nameSearchValue: debouncedName,
        descriptionSearchValue: '',
        selectedStates: states,
        selectedCategoryIds: categoryIds,
        selectedSectionIds: sectionIds,
        selectedTags: tagIds,
        assignmentParticipation: participation,
        skip: page * pageSize,
        take: pageSize,
      }),
    placeholderData: keepPreviousData,
  });

  const hasActiveFilters =
    participation !== null ||
    states.length > 0 ||
    categoryIds.length > 0 ||
    sectionIds.length > 0 ||
    tagIds.length > 0 ||
    nameInput !== '' ||
    codeInput !== '';

  const clearFilters = () => {
    setNameInput('');
    setCodeInput('');
    setSearchParams(new URLSearchParams(), { replace: true });
  };

  const csvExport = useMutation({
    mutationFn: async () => {
      const result = await assignmentsApi.personalList({
        yearFilter: year,
        codeSearchValue: debouncedCode,
        nameSearchValue: debouncedName,
        descriptionSearchValue: '',
        selectedStates: states,
        selectedCategoryIds: categoryIds,
        selectedSectionIds: sectionIds,
        selectedTags: tagIds,
        assignmentParticipation: participation,
        skip: 0,
        take: 9999,
      });
      const headers = ['Číslo', 'Název', 'Stav', 'Priorita', 'Řešitelé', 'Zahájeno', 'Termín', 'Splněno %'];
      const rows = result.items.map((a) => [
        formatAssignmentCode(a.code),
        a.name,
        stateLabels[a.state] ?? String(a.state),
        priorityLabels[a.priority] ?? String(a.priority),
        formatPeople(a.solverList),
        formatDate(a.dateStarted),
        a.dateOfExpectedCompletion ? formatDate(a.dateOfExpectedCompletion) : '',
        String(a.percentFinished),
      ]);
      saveBlob(generateCsvBlob(headers, rows), `my_assignments_${year}.csv`);
    },
  });

  const queryClient = useQueryClient();
  const { selected, toggle, toggleAll, clear } = useRowSelection();
  const [confirmDeleteOpen, setConfirmDeleteOpen] = useState(false);
  const [bulkSnackbar, setBulkSnackbar] = useState<string | null>(null);
  const rowIds = list.data?.items.map((a) => a.id) ?? [];

  
  
  const statesKey = states.join(',');
  const categoryIdsKey = categoryIds.join(',');
  const sectionIdsKey = sectionIds.join(',');
  const tagIdsKey = tagIds.join(',');
  useEffect(() => {
    clear();
  }, [
    page,
    pageSize,
    year,
    statesKey,
    categoryIdsKey,
    sectionIdsKey,
    tagIdsKey,
    debouncedName,
    debouncedCode,
    participation,
    clear,
  ]);

  const exportSelected = () => {
    const rows = (list.data?.items ?? []).filter((a) => selected.has(a.id));
    const headers = ['Číslo', 'Název', 'Stav', 'Priorita', 'Řešitelé', 'Zahájeno', 'Termín', 'Splněno %'];
    const csvRows = rows.map((a) => [
      formatAssignmentCode(a.code),
      a.name,
      stateLabels[a.state] ?? String(a.state),
      priorityLabels[a.priority] ?? String(a.priority),
      formatPeople(a.solverList),
      formatDate(a.dateStarted),
      a.dateOfExpectedCompletion ? formatDate(a.dateOfExpectedCompletion) : '',
      String(a.percentFinished),
    ]);
    saveBlob(generateCsvBlob(headers, csvRows), `my_assignments_selection_${year}.csv`);
  };

  const deleteSelected = useMutation({
    mutationFn: async () => {
      await Promise.all([...selected].map((id) => assignmentsApi.delete(id)));
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['assignments'] });
      setBulkSnackbar('Vybrané úkoly byly smazány.');
      clear();
      setConfirmDeleteOpen(false);
    },
    onError: () => {
      setBulkSnackbar('Některé úkoly se nepodařilo smazat.');
      setConfirmDeleteOpen(false);
    },
  });

  return (
    <>
      <PageHeader title="Osobní zobrazení" subtitle="Úkoly, na kterých se podílíte, podle vaší role." />

      <QueryStateGate isPending={counts.isPending} error={counts.error}>
        <Grid container spacing={2} sx={{ mb: 3 }}>
          {counts.data &&
            participationCards.map((card) => (
              <Grid key={card.title} size={{ xs: 6, md: 2.4 }}>
                <ParticipationCard
                  title={card.title}
                  counts={countsFor(counts.data, card.participation)}
                  selected={participation === card.participation}
                  activeStates={states}
                  onClick={() => patchParams({ part: String(card.participation), s: null })}
                  onSelectState={(s) =>
                    patchParams({ part: String(card.participation), s: String(s) })
                  }
                />
              </Grid>
            ))}
        </Grid>
      </QueryStateGate>

      <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2} sx={{ mb: 2 }} flexWrap="wrap">
        <TextField
          select
          size="small"
          label="Rok"
          value={year}
          onChange={(e) => setYear(Number(e.target.value))}
          sx={{ minWidth: 110 }}
        >
          {yearOptions.map((y) => (
            <MenuItem key={y} value={y}>
              {y}
            </MenuItem>
          ))}
        </TextField>
        <FormControl size="small" sx={{ minWidth: 150 }}>
          <InputLabel>Stav</InputLabel>
          <Select
            multiple
            value={states}
            onChange={(e) => {
              const vals = (Array.isArray(e.target.value) ? e.target.value : [e.target.value]).map(
                Number,
              ) as AssignmentStateFilter[];
              patchParams({ s: vals.length ? vals.join(',') : null });
            }}
            input={<OutlinedInput label="Stav" />}
            renderValue={(selected) =>
              selected.map((s) => stateFilterLabels[s] ?? String(s)).join(', ')
            }
          >
            {Object.entries(stateFilterLabels).map(([value, label]) => (
              <MenuItem key={value} value={Number(value)}>
                {label}
              </MenuItem>
            ))}
          </Select>
        </FormControl>
        <FormControl size="small" sx={{ minWidth: 160 }}>
          <InputLabel>Kategorie</InputLabel>
          <Select
            multiple
            value={categoryIds}
            onChange={(e) => {
              const vals = (Array.isArray(e.target.value) ? e.target.value : [e.target.value]).map(
                Number,
              );
              patchParams({ cat: vals.length ? vals.join(',') : null });
            }}
            input={<OutlinedInput label="Kategorie" />}
            renderValue={(selected) =>
              selected
                .map((id) => categoriesQuery.data?.find((c) => c.id === id)?.name ?? String(id))
                .join(', ')
            }
          >
            {(categoriesQuery.data ?? []).map((c) => (
              <MenuItem key={c.id} value={c.id}>
                {c.name}
              </MenuItem>
            ))}
          </Select>
        </FormControl>
        <FormControl size="small" sx={{ minWidth: 160 }}>
          <InputLabel>Středisko</InputLabel>
          <Select
            multiple
            value={sectionIds}
            onChange={(e) => {
              const vals = (Array.isArray(e.target.value) ? e.target.value : [e.target.value]).map(
                Number,
              );
              patchParams({ ctr: vals.length ? vals.join(',') : null });
            }}
            input={<OutlinedInput label="Středisko" />}
            renderValue={(selected) =>
              selected
                .map((id) => sectionsQuery.data?.find((c) => c.id === id)?.name ?? String(id))
                .join(', ')
            }
          >
            {(sectionsQuery.data ?? []).map((c) => (
              <MenuItem key={c.id} value={c.id}>
                {c.name}
              </MenuItem>
            ))}
          </Select>
        </FormControl>
        <FormControl size="small" sx={{ minWidth: 180 }}>
          <InputLabel>Štítky</InputLabel>
          <Select
            multiple
            value={tagIds}
            onChange={(e) => {
              const vals = (Array.isArray(e.target.value) ? e.target.value : [e.target.value]).map(
                Number,
              );
              patchParams({ tg: vals.length ? vals.join(',') : null });
            }}
            input={<OutlinedInput label="Štítky" />}
            renderValue={(selected) =>
              selected
                .map((id) => tagsQuery.data?.find((t) => t.id === id)?.name ?? String(id))
                .join(', ')
            }
          >
            {(tagsQuery.data ?? []).map((t) => (
              <MenuItem key={t.id} value={t.id}>
                {t.name}
              </MenuItem>
            ))}
          </Select>
        </FormControl>
        <TextField
          size="small"
          label="Číslo"
          value={codeInput}
          onChange={(e) => setCodeInput(e.target.value)}
          sx={{ width: 140 }}
        />
        <TextField
          size="small"
          label="Název"
          value={nameInput}
          onChange={(e) => setNameInput(e.target.value)}
          sx={{ flexGrow: 1, maxWidth: 360 }}
        />
        {hasActiveFilters && (
          <Button size="small" startIcon={<FilterAltOffIcon />} onClick={clearFilters}>
            Zrušit filtry
          </Button>
        )}
        <Button
          size="small"
          startIcon={<DownloadIcon />}
          onClick={() => csvExport.mutate()}
          disabled={csvExport.isPending}
        >
          CSV
        </Button>
      </Stack>

      <BulkActionBar
        count={selected.size}
        onExport={exportSelected}
        onDelete={() => setConfirmDeleteOpen(true)}
        onCancel={clear}
        deleting={deleteSelected.isPending}
      />

      <QueryStateGate isPending={list.isPending} error={list.error}>
        <Paper variant="outlined">
          {list.isFetching && <LinearProgress />}
          <TableContainer>
            <Table size="small">
              <TableHead>
                <TableRow>
                  <TableCell padding="checkbox">
                    <Checkbox
                      size="small"
                      indeterminate={selected.size > 0 && rowIds.some((id) => !selected.has(id))}
                      checked={rowIds.length > 0 && rowIds.every((id) => selected.has(id))}
                      onChange={() => toggleAll(rowIds)}
                    />
                  </TableCell>
                  <TableCell>Číslo</TableCell>
                  <TableCell>Název</TableCell>
                  <TableCell>Stav</TableCell>
                  <TableCell>Priorita</TableCell>
                  <TableCell>Řešitelé</TableCell>
                  <TableCell>Zahájeno</TableCell>
                  <TableCell>Termín</TableCell>
                  <TableCell align="right">Splněno</TableCell>
                </TableRow>
              </TableHead>
              <TableBody>
                {list.data?.items.map((assignment) => (
                  <TableRow
                    key={assignment.id}
                    hover
                    sx={{ cursor: 'pointer' }}
                    onClick={() => navigate(`/assignments/${assignment.id}`)}
                  >
                    <TableCell padding="checkbox" onClick={(e) => e.stopPropagation()}>
                      <Checkbox
                        size="small"
                        checked={selected.has(assignment.id)}
                        onChange={() => toggle(assignment.id)}
                      />
                    </TableCell>
                    <TableCell sx={{ whiteSpace: 'nowrap' }}>{formatAssignmentCode(assignment.code)}</TableCell>
                    <TableCell>{assignment.name}</TableCell>
                    <TableCell>
                      <StateChip state={assignment.state} />
                    </TableCell>
                    <TableCell>
                      <PriorityChip priority={assignment.priority} />
                    </TableCell>
                    <TableCell>{formatPeople(assignment.solverList)}</TableCell>
                    <TableCell sx={{ whiteSpace: 'nowrap' }}>{formatDate(assignment.dateStarted)}</TableCell>
                    <TableCell sx={{ whiteSpace: 'nowrap' }}>
                      {formatDate(assignment.dateOfExpectedCompletion)}
                    </TableCell>
                    <TableCell align="right">{assignment.percentFinished} %</TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </TableContainer>
          {list.data?.items.length === 0 && (
            <EmptyState message="Zadaným filtrům neodpovídají žádné úkoly." />
          )}
          <TablePagination
            component="div"
            count={list.data?.totalCount ?? 0}
            page={page}
            onPageChange={(_, newPage) =>
              setSearchParams(
                (prev) => {
                  const next = new URLSearchParams(prev);
                  next.set('p', String(newPage));
                  return next;
                },
                { replace: true },
              )
            }
            rowsPerPage={pageSize}
            onRowsPerPageChange={(e) => patchParams({ ps: e.target.value })}
            rowsPerPageOptions={[10, 25, 50]}
            labelRowsPerPage="Řádků na stránku:"
            labelDisplayedRows={({ from, to, count }) => `${from}–${to} z ${count}`}
          />
        </Paper>
      </QueryStateGate>

      <ConfirmDialog
        open={confirmDeleteOpen}
        title="Smazat úkoly"
        text={`Opravdu chcete smazat ${selected.size} vybraných úkolů? Akci nelze vrátit.`}
        confirmLabel="Smazat"
        onConfirm={() => deleteSelected.mutate()}
        onClose={() => setConfirmDeleteOpen(false)}
      />

      <Snackbar
        open={bulkSnackbar !== null}
        autoHideDuration={3000}
        onClose={() => setBulkSnackbar(null)}
        message={bulkSnackbar}
      />
    </>
  );
}
