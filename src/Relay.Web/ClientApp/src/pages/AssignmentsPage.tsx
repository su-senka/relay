import { Fragment, useEffect, useState } from 'react';
import { Link, useNavigate, useSearchParams } from 'react-router';
import AddIcon from '@mui/icons-material/Add';
import ChevronRightIcon from '@mui/icons-material/ChevronRight';
import DownloadIcon from '@mui/icons-material/Download';
import ExpandMoreIcon from '@mui/icons-material/ExpandMore';
import {
  Box,
  Button,
  Card,
  CardActionArea,
  Checkbox,
  FormControl,
  Grid,
  IconButton,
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
  TableSortLabel,
  TextField,
  Tooltip,
  Typography,
} from '@mui/material';
import { keepPreviousData, useMutation, useQueries, useQuery, useQueryClient } from '@tanstack/react-query';
import { assignmentsApi } from '../api/clients/assignments';
import { saveBlob } from '../api/http';
import { categoriesApi, sectionsLookupApi, tagsApi } from '../api/clients/lookups';
import { AssignmentStateFilter, ListAssignmentsSortField } from '../api/contracts';
import type { PersonRef } from '../api/contracts';
import { PriorityChip, StateChip } from '../components/AssignmentChips';
import { BulkActionBar } from '../components/BulkActionBar';
import { ConfirmDialog } from '../components/ConfirmDialog';
import { EmptyState } from '../components/EmptyState';
import { PageHeader } from '../components/PageHeader';
import { QueryStateGate } from '../components/QueryStateGate';
import { SinglePersonPicker } from '../components/SinglePersonPicker';
import { useChosenDepartment } from '../context/department';
import { useSelectedYear, yearOptions } from '../context/year';
import { useDebouncedValue } from '../hooks/useDebouncedValue';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { useRowSelection } from '../hooks/useRowSelection';
import { formatAssignmentCode, formatDate, formatPeople, priorityLabels, stateLabels } from '../lib/format';
import { generateCsvBlob } from '../lib/csv';

const stateFilterLabels: Record<string, string> = {
  '0': 'Probíhá',
  '1': 'Splněný',
  '2': 'Zrušený',
  '3': 'Ke kontrole',
  '4': 'Po termínu',
};


function SortableHeader({
  field,
  label,
  align,
  sortBy,
  sortDescending,
  onSort,
}: {
  field: ListAssignmentsSortField;
  label: string;
  align?: 'right';
  sortBy: ListAssignmentsSortField | null;
  sortDescending: boolean;
  onSort: (field: ListAssignmentsSortField) => void;
}) {
  const active = sortBy === field;
  return (
    <TableCell align={align} sortDirection={active ? (sortDescending ? 'desc' : 'asc') : false}>
      <TableSortLabel
        active={active}
        direction={active && sortDescending ? 'desc' : 'asc'}
        onClick={() => onSort(field)}
      >
        {label}
      </TableSortLabel>
    </TableCell>
  );
}


function SubordinateRows({ parentId, depth }: { parentId: number; depth: number }) {
  const navigate = useNavigate();
  const [expanded, setExpanded] = useState<Set<number>>(new Set());
  const toggleExpand = (id: number) =>
    setExpanded((prev) => {
      const next = new Set(prev);
      if (next.has(id)) next.delete(id);
      else next.add(id);
      return next;
    });

  const query = useQuery({
    queryKey: ['assignments', 'subordinates', parentId],
    queryFn: () => assignmentsApi.subordinates(parentId),
    staleTime: 30_000,
  });

  if (query.isPending) {
    return (
      <TableRow>
        <TableCell colSpan={10} sx={{ p: 0 }}>
          <LinearProgress />
        </TableCell>
      </TableRow>
    );
  }

  if (!query.data?.length) return null;

  return (
    <>
      {query.data.map((sub) => (
        <Fragment key={sub.id}>
          <TableRow
            hover
            sx={{ cursor: 'pointer' }}
            onClick={() => navigate(`/assignments/${sub.id}`)}
          >
            <TableCell sx={{ p: 0.5 }} />
            <TableCell sx={{ p: 0.5 }}>
              {sub.hasChildren && (
                <IconButton
                  size="small"
                  onClick={(e) => {
                    e.stopPropagation();
                    toggleExpand(sub.id);
                  }}
                >
                  {expanded.has(sub.id) ? (
                    <ExpandMoreIcon fontSize="small" />
                  ) : (
                    <ChevronRightIcon fontSize="small" />
                  )}
                </IconButton>
              )}
            </TableCell>
            <TableCell sx={{ pl: 2 + depth * 2, whiteSpace: 'nowrap' }}>
              {formatAssignmentCode(sub.code)}
            </TableCell>
            <TableCell>
              <Tooltip title={sub.description} placement="bottom-start">
                <Typography variant="body2">↳ {sub.name}</Typography>
              </Tooltip>
            </TableCell>
            <TableCell>
              <StateChip state={sub.state} />
            </TableCell>
            <TableCell>
              <PriorityChip priority={sub.priority} />
            </TableCell>
            <TableCell>{formatPeople(sub.solverList)}</TableCell>
            <TableCell>{sub.category?.name ?? '–'}</TableCell>
            <TableCell sx={{ whiteSpace: 'nowrap' }}>{formatDate(sub.dateOfExpectedCompletion)}</TableCell>
            <TableCell align="right">{sub.percentFinished} %</TableCell>
          </TableRow>
          {expanded.has(sub.id) && <SubordinateRows parentId={sub.id} depth={depth + 1} />}
        </Fragment>
      ))}
    </>
  );
}


const statusTiles = [
  { key: 'ongoing', label: 'Probíhá', states: [AssignmentStateFilter.Ongoing], color: 'info.main' },
  { key: 'review', label: 'Ke kontrole', states: [AssignmentStateFilter.InReview], color: 'warning.main' },
  { key: 'overdue', label: 'Po termínu', states: [AssignmentStateFilter.Overdue], color: 'error.main' },
  { key: 'completed', label: 'Splněné', states: [AssignmentStateFilter.Completed], color: 'success.main' },
  { key: 'total', label: 'Celkem', states: [] as AssignmentStateFilter[], color: 'text.primary' },
] as const;


export function AssignmentsPage() {
  const navigate = useNavigate();
  const [searchParams, setSearchParams] = useSearchParams();
  const { data: department, isPending: departmentPending } = useChosenDepartment();
  useDocumentTitle('Přehled úkolů');
  const { year, setYear } = useSelectedYear();

  
  const states = (searchParams.get('s') ?? '')
    ? (searchParams.get('s')!.split(',').map(Number) as AssignmentStateFilter[])
    : [];
  const solverGuid = searchParams.get('sg') ?? '';
  const solverDisplayName = searchParams.get('sn') ?? '';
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

  
  const sortByParam = searchParams.get('sb');
  const sortBy: ListAssignmentsSortField | null =
    sortByParam !== null && sortByParam !== '' ? (Number(sortByParam) as ListAssignmentsSortField) : null;
  const sortDescending = searchParams.get('sd') === '1';

  
  const [nameInput, setNameInput] = useState(() => searchParams.get('n') ?? '');
  const [codeInput, setCodeInput] = useState(() => searchParams.get('c') ?? '');
  const debouncedName = useDebouncedValue(nameInput, 400);
  const debouncedCode = useDebouncedValue(codeInput, 400);

  const solver: PersonRef | null = solverGuid
    ? { guid: solverGuid, displayName: solverDisplayName, username: '', email: '' }
    : null;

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

  const query = useQuery({
    queryKey: [
      'assignments',
      'list',
      department?.id,
      year,
      states,
      debouncedName,
      debouncedCode,
      solverGuid,
      categoryIds,
      sectionIds,
      tagIds,
      page,
      pageSize,
      sortBy,
      sortDescending,
    ],
    queryFn: () =>
      assignmentsApi.list({
        isGlobalSearch: false,
        departmentId: department!.id,
        year,
        skip: page * pageSize,
        take: pageSize,
        code: debouncedCode,
        name: debouncedName,
        states,
        solver: solverGuid || null,
        categories: categoryIds,
        sections: sectionIds,
        tagIds,
        sortBy,
        sortDescending,
      }),
    enabled: department !== undefined,
    placeholderData: keepPreviousData,
  });

  
  
  const tileQueries = useQueries({
    queries: statusTiles.map((tile) => ({
      queryKey: [
        'assignments',
        'status-count',
        department?.id,
        year,
        tile.key,
        debouncedName,
        debouncedCode,
        solverGuid,
        categoryIds,
        sectionIds,
        tagIds,
      ],
      queryFn: () =>
        assignmentsApi
          .list({
            isGlobalSearch: false,
            departmentId: department!.id,
            year,
            skip: 0,
            take: 1,
            code: debouncedCode,
            name: debouncedName,
            states: [...tile.states],
            solver: solverGuid || null,
            categories: categoryIds,
            sections: sectionIds,
            tagIds,
          })
          .then((r) => r.count),
      enabled: department !== undefined,
      staleTime: 30_000,
      placeholderData: keepPreviousData,
    })),
  });

  const handleSort = (field: ListAssignmentsSortField) => {
    
    if (sortBy !== field) patchParams({ sb: String(field), sd: null });
    else if (!sortDescending) patchParams({ sb: String(field), sd: '1' });
    else patchParams({ sb: null, sd: null });
  };

  const [expanded, setExpanded] = useState<Set<number>>(new Set());
  const toggleExpand = (id: number) =>
    setExpanded((prev) => {
      const next = new Set(prev);
      if (next.has(id)) next.delete(id);
      else next.add(id);
      return next;
    });

  const csvExport = useMutation({
    mutationFn: async () => {
      const result = await assignmentsApi.list({
        isGlobalSearch: false,
        departmentId: department!.id,
        year,
        skip: 0,
        take: 9999,
        code: debouncedCode,
        name: debouncedName,
        states,
        solver: solverGuid || null,
        categories: categoryIds,
        sections: sectionIds,
        tagIds,
        sortBy,
        sortDescending,
      });
      const headers = ['Číslo', 'Název', 'Stav', 'Priorita', 'Kategorie', 'Termín', 'Splněno %', 'Řešitelé'];
      const rows = result.results.map((a) => [
        formatAssignmentCode(a.code),
        a.name,
        stateLabels[a.state] ?? String(a.state),
        priorityLabels[a.priority] ?? String(a.priority),
        a.category?.name ?? '',
        a.dateOfExpectedCompletion ? formatDate(a.dateOfExpectedCompletion) : '',
        String(a.percentFinished),
        formatPeople(a.solverList),
      ]);
      saveBlob(generateCsvBlob(headers, rows), `assignments_${year}.csv`);
    },
  });

  const queryClient = useQueryClient();
  const { selected, toggle, toggleAll, clear } = useRowSelection();
  const [confirmDeleteOpen, setConfirmDeleteOpen] = useState(false);
  const [bulkSnackbar, setBulkSnackbar] = useState<string | null>(null);
  const rowIds = query.data?.results.map((a) => a.id) ?? [];

  
  
  const statesKey = states.join(',');
  const categoryIdsKey = categoryIds.join(',');
  const sectionIdsKey = sectionIds.join(',');
  const tagIdsKey = tagIds.join(',');
  useEffect(() => {
    clear();
  }, [page, pageSize, year, statesKey, debouncedName, debouncedCode, solverGuid, categoryIdsKey, sectionIdsKey, tagIdsKey, clear]);

  const exportSelected = () => {
    const rows = (query.data?.results ?? []).filter((a) => selected.has(a.id));
    const headers = ['Číslo', 'Název', 'Stav', 'Priorita', 'Kategorie', 'Termín', 'Splněno %', 'Řešitelé'];
    const csvRows = rows.map((a) => [
      formatAssignmentCode(a.code),
      a.name,
      stateLabels[a.state] ?? String(a.state),
      priorityLabels[a.priority] ?? String(a.priority),
      a.category?.name ?? '',
      a.dateOfExpectedCompletion ? formatDate(a.dateOfExpectedCompletion) : '',
      String(a.percentFinished),
      formatPeople(a.solverList),
    ]);
    saveBlob(generateCsvBlob(headers, csvRows), `assignments_selection_${year}.csv`);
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
      <PageHeader
        title="Přehled úkolů"
        subtitle={department ? `Primární úkoly útvaru ${department.abbreviation || department.departmentName}` : undefined}
        actions={
          <Stack direction="row" spacing={1}>
            <Button
              size="small"
              startIcon={<DownloadIcon />}
              onClick={() => csvExport.mutate()}
              disabled={csvExport.isPending || !department}
            >
              CSV
            </Button>
            <Button component={Link} to="/assignments/new" variant="contained" startIcon={<AddIcon />}>
              Nový úkol
            </Button>
          </Stack>
        }
      />

      <Grid container spacing={1.5} sx={{ mb: 2 }}>
        {statusTiles.map((tile, i) => {
          const isTotal = tile.states.length === 0;
          const tileStates = tile.states as readonly AssignmentStateFilter[];
          const active = isTotal
            ? states.length === 0
            : states.length === tileStates.length && states.every((s) => tileStates.includes(s));
          const count = tileQueries[i]?.data;
          return (
            <Grid key={tile.key} size={{ xs: 6, sm: 4, md: 2.4 }}>
              <Card variant="outlined" sx={{ borderColor: active ? tile.color : undefined }}>
                <CardActionArea
                  onClick={() => patchParams({ s: isTotal ? null : tile.states.join(',') })}
                  sx={{ py: 1.25, px: 1.5 }}
                >
                  <Typography variant="h5" sx={{ color: tile.color, lineHeight: 1.2 }}>
                    {count ?? '–'}
                  </Typography>
                  <Typography variant="caption" color="text.secondary">
                    {tile.label}
                  </Typography>
                </CardActionArea>
              </Card>
            </Grid>
          );
        })}
      </Grid>

      <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2} sx={{ mb: 1 }} flexWrap="wrap">
        <TextField
          select
          size="small"
          label="Rok"
          value={year}
          onChange={(e) => setYear(Number(e.target.value))}
          sx={{ minWidth: 100 }}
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
              );
              patchParams({ s: vals.length ? vals.join(',') : null });
            }}
            input={<OutlinedInput label="Stav" />}
            renderValue={(selected) =>
              selected.map((s) => stateFilterLabels[String(s)] ?? String(s)).join(', ')
            }
          >
            {Object.entries(stateFilterLabels).map(([value, label]) => (
              <MenuItem key={value} value={Number(value)}>
                {label}
              </MenuItem>
            ))}
          </Select>
        </FormControl>
        <TextField
          size="small"
          label="Název"
          value={nameInput}
          onChange={(e) => setNameInput(e.target.value)}
          sx={{ flexGrow: 1, maxWidth: 400 }}
        />
      </Stack>

      <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2} sx={{ mb: 2 }} flexWrap="wrap">
        <TextField
          size="small"
          label="Číslo"
          value={codeInput}
          onChange={(e) => setCodeInput(e.target.value)}
          sx={{ width: 140 }}
        />
        <Box sx={{ minWidth: 220 }}>
          <SinglePersonPicker
            label="Řešitel"
            value={solver}
            onChange={(p) => patchParams({ sg: p?.guid ?? null, sn: p?.displayName ?? null })}
          />
        </Box>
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
      </Stack>

      <BulkActionBar
        count={selected.size}
        onExport={exportSelected}
        onDelete={() => setConfirmDeleteOpen(true)}
        onCancel={clear}
        deleting={deleteSelected.isPending}
      />

      <QueryStateGate isPending={departmentPending || query.isPending} error={query.error}>
        <Paper variant="outlined">
          {query.isFetching && <LinearProgress />}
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
                  <TableCell sx={{ width: 32, p: 0.5 }} />
                  <SortableHeader
                    field={ListAssignmentsSortField.Code}
                    label="Číslo"
                    sortBy={sortBy}
                    sortDescending={sortDescending}
                    onSort={handleSort}
                  />
                  <SortableHeader
                    field={ListAssignmentsSortField.Name}
                    label="Název"
                    sortBy={sortBy}
                    sortDescending={sortDescending}
                    onSort={handleSort}
                  />
                  <SortableHeader
                    field={ListAssignmentsSortField.State}
                    label="Stav"
                    sortBy={sortBy}
                    sortDescending={sortDescending}
                    onSort={handleSort}
                  />
                  <TableCell>Priorita</TableCell>
                  <TableCell>Řešitelé</TableCell>
                  <TableCell>Kategorie</TableCell>
                  <SortableHeader
                    field={ListAssignmentsSortField.DateOfExpectedCompletion}
                    label="Termín"
                    sortBy={sortBy}
                    sortDescending={sortDescending}
                    onSort={handleSort}
                  />
                  <SortableHeader
                    field={ListAssignmentsSortField.PercentFinished}
                    label="Splněno"
                    align="right"
                    sortBy={sortBy}
                    sortDescending={sortDescending}
                    onSort={handleSort}
                  />
                </TableRow>
              </TableHead>
              <TableBody>
                {query.data?.results.map((assignment) => (
                  <Fragment key={assignment.id}>
                    <TableRow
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
                      <TableCell sx={{ p: 0.5 }}>
                        {assignment.level === 0 && assignment.hasChildren && (
                          <IconButton
                            size="small"
                            onClick={(e) => {
                              e.stopPropagation();
                              toggleExpand(assignment.id);
                            }}
                          >
                            {expanded.has(assignment.id) ? (
                              <ExpandMoreIcon fontSize="small" />
                            ) : (
                              <ChevronRightIcon fontSize="small" />
                            )}
                          </IconButton>
                        )}
                      </TableCell>
                      <TableCell sx={{ whiteSpace: 'nowrap' }}>{formatAssignmentCode(assignment.code)}</TableCell>
                      <TableCell>
                        <Tooltip title={assignment.description} placement="bottom-start">
                          <Typography variant="body2">{assignment.name}</Typography>
                        </Tooltip>
                      </TableCell>
                      <TableCell>
                        <StateChip state={assignment.state} />
                      </TableCell>
                      <TableCell>
                        <PriorityChip priority={assignment.priority} />
                      </TableCell>
                      <TableCell>{formatPeople(assignment.solverList)}</TableCell>
                      <TableCell>{assignment.category?.name ?? '–'}</TableCell>
                      <TableCell sx={{ whiteSpace: 'nowrap' }}>
                        {formatDate(assignment.dateOfExpectedCompletion)}
                      </TableCell>
                      <TableCell align="right">{assignment.percentFinished} %</TableCell>
                    </TableRow>
                    {expanded.has(assignment.id) && (
                      <SubordinateRows parentId={assignment.id} depth={1} />
                    )}
                  </Fragment>
                ))}
              </TableBody>
            </Table>
          </TableContainer>
          {query.data?.results.length === 0 && (
            <EmptyState message="Zadaným filtrům neodpovídají žádné úkoly." />
          )}
          <TablePagination
            component="div"
            count={query.data?.count ?? 0}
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
