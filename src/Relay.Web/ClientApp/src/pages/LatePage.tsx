import { useEffect, useState } from 'react';
import { useNavigate } from 'react-router';
import CheckCircleIcon from '@mui/icons-material/CheckCircle';
import DownloadIcon from '@mui/icons-material/Download';
import TodayIcon from '@mui/icons-material/Today';
import WarningIcon from '@mui/icons-material/Warning';
import {
  Alert,
  Button,
  Checkbox,
  Chip,
  Grid,
  LinearProgress,
  Paper,
  Snackbar,
  Stack,
  Tab,
  Table,
  TableBody,
  TableCell,
  TableContainer,
  TableHead,
  TablePagination,
  TableRow,
  Tabs,
  Typography,
} from '@mui/material';
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { assignmentsApi } from '../api/clients/assignments';
import { sectionsApi } from '../api/clients/sections';
import { saveBlob } from '../api/http';
import { BulkActionBar } from '../components/BulkActionBar';
import { ConfirmDialog } from '../components/ConfirmDialog';
import { EmptyState } from '../components/EmptyState';
import { PageHeader } from '../components/PageHeader';
import { SectionStatCard } from '../components/SectionStatCard';
import { QueryStateGate } from '../components/QueryStateGate';
import { useChosenDepartment } from '../context/department';
import { useRowSelection } from '../hooks/useRowSelection';
import { useSelectedYear } from '../context/year';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { currentYear, daysLate, formatAssignmentCode, formatDate, formatPeople } from '../lib/format';
import { generateCsvBlob } from '../lib/csv';


function YearTabLabel({ year, totalUnclosed }: { year: number; totalUnclosed: number }) {
  const isCurrent = year === currentYear;
  const icon = isCurrent ? (
    <TodayIcon fontSize="small" color="success" />
  ) : totalUnclosed > 0 ? (
    <WarningIcon fontSize="small" color="error" />
  ) : (
    <CheckCircleIcon fontSize="small" color="disabled" />
  );

  return (
    <Stack direction="row" spacing={1} alignItems="center">
      {icon}
      <span>
        {year}
        {isCurrent && ' (Aktuální)'}
      </span>
      {totalUnclosed > 0 && <Chip size="small" color="error" label={`${totalUnclosed} po termínu`} />}
    </Stack>
  );
}


function YearContent({ year, departmentId }: { year: number; departmentId: number }) {
  const navigate = useNavigate();
  const [selectedSectionId, setSelectedSectionId] = useState(0);
  const [page, setPage] = useState(0);
  const [pageSize, setPageSize] = useState(10);
  const [exporting, setExporting] = useState(false);

  const handleExport = async () => {
    setExporting(true);
    try {
      const { blob, fileName } = await assignmentsApi.exportLateAssignments({
        year,
        departmentId,
        sectionId: selectedSectionId,
        pageNumber: 1,
        pageSize: 9999,
      });
      saveBlob(blob, fileName);
    } catch {
      
    } finally {
      setExporting(false);
    }
  };

  const sections = useQuery({
    queryKey: ['sections', 'statistics', departmentId, year],
    queryFn: () => sectionsApi.statistics({ year, departmentId, sectionIds: [], returnAllSections: true }),
  });

  const late = useQuery({
    queryKey: ['assignments', 'late', departmentId, year, selectedSectionId, page, pageSize],
    queryFn: () =>
      assignmentsApi.lateAssignments({
        year,
        departmentId,
        sectionId: selectedSectionId,
        pageNumber: page + 1,
        pageSize,
      }),
    placeholderData: keepPreviousData,
  });

  const selectSection = (id: number) => {
    setSelectedSectionId(id);
    setPage(0);
  };

  const queryClient = useQueryClient();
  const { selected, toggle, toggleAll, clear } = useRowSelection();
  const [confirmDeleteOpen, setConfirmDeleteOpen] = useState(false);
  const [bulkSnackbar, setBulkSnackbar] = useState<string | null>(null);
  const rowIds = late.data?.lateAssignments.map((a) => a.id) ?? [];

  
  useEffect(() => {
    clear();
  }, [page, pageSize, selectedSectionId, year, clear]);

  const exportSelected = () => {
    const rows = (late.data?.lateAssignments ?? []).filter((a) => selected.has(a.id));
    const headers = ['Číslo', 'Název úkolu', 'Celek', 'Termín', 'Dní po termínu', 'Řešitelé', 'Splněno %'];
    const csvRows = rows.map((a) => [
      formatAssignmentCode(a.code),
      a.name,
      a.sections.length === 0 ? '' : a.sections.map((c) => c.milName).join(', '),
      a.dateOfExpectedCompletion ? formatDate(a.dateOfExpectedCompletion) : '',
      String(daysLate(a.dateOfExpectedCompletion)),
      formatPeople(a.solverList),
      String(a.percentFinished),
    ]);
    saveBlob(generateCsvBlob(headers, csvRows), `late_assignments_selection_${year}.csv`);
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
    <Stack spacing={3}>
      <QueryStateGate isPending={sections.isPending} error={sections.error}>
        {sections.data && sections.data.sectionList.length > 0 && (
          <div>
            <Stack direction="row" alignItems="center" spacing={2} sx={{ mb: 1 }}>
              <Typography variant="subtitle1">Přehled podle celků</Typography>
              {selectedSectionId !== 0 && (
                <Button size="small" onClick={() => selectSection(0)}>
                  Vše
                </Button>
              )}
            </Stack>
            <Grid container spacing={2}>
              {sections.data.sectionList.map((section) => (
                <Grid key={section.id} size={{ xs: 12, sm: 6, md: 3 }}>
                  <SectionStatCard
                    section={section}
                    selected={selectedSectionId === section.id}
                    onClick={() => selectSection(selectedSectionId === section.id ? 0 : section.id)}
                  />
                </Grid>
              ))}
            </Grid>
          </div>
        )}
      </QueryStateGate>

      <BulkActionBar
        count={selected.size}
        onExport={exportSelected}
        onDelete={() => setConfirmDeleteOpen(true)}
        onCancel={clear}
        deleting={deleteSelected.isPending}
      />

      <QueryStateGate isPending={late.isPending} error={late.error}>
        <Paper variant="outlined">
          {late.isFetching && <LinearProgress />}
          <Stack direction="row" justifyContent="flex-end" sx={{ px: 1, pt: 1 }}>
            <Button
              size="small"
              startIcon={<DownloadIcon />}
              onClick={handleExport}
              disabled={exporting || (late.data?.totalCount ?? 0) === 0}
            >
              Exportovat do Excelu
            </Button>
          </Stack>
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
                  <TableCell>Název úkolu</TableCell>
                  <TableCell>Celek</TableCell>
                  <TableCell>Termín</TableCell>
                  <TableCell align="right">Dní po termínu</TableCell>
                  <TableCell>Řešitelé</TableCell>
                  <TableCell align="right">Dokončení</TableCell>
                </TableRow>
              </TableHead>
              <TableBody>
                {late.data?.lateAssignments.map((assignment) => (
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
                      {assignment.sections.length === 0
                        ? '–'
                        : assignment.sections.map((c) => c.milName).join(', ')}
                    </TableCell>
                    <TableCell sx={{ whiteSpace: 'nowrap' }}>
                      {formatDate(assignment.dateOfExpectedCompletion)}
                    </TableCell>
                    <TableCell align="right">
                      <Chip
                        size="small"
                        color="error"
                        variant="outlined"
                        label={daysLate(assignment.dateOfExpectedCompletion)}
                      />
                    </TableCell>
                    <TableCell>{formatPeople(assignment.solverList)}</TableCell>
                    <TableCell align="right">{assignment.percentFinished} %</TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </TableContainer>
          {late.data?.lateAssignments.length === 0 && (
            <EmptyState message="Žádné úkoly po termínu. Výborně!" />
          )}
          <TablePagination
            component="div"
            count={late.data?.totalCount ?? 0}
            page={page}
            onPageChange={(_, newPage) => setPage(newPage)}
            rowsPerPage={pageSize}
            onRowsPerPageChange={(e) => {
              setPageSize(Number(e.target.value));
              setPage(0);
            }}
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
    </Stack>
  );
}


export function LatePage() {
  const { data: department, isPending: departmentPending } = useChosenDepartment();
  useDocumentTitle('Úkoly po termínu');
  const { year: globalYear } = useSelectedYear();
  const [selectedYear, setSelectedYear] = useState<number | null>(null);

  const years = useQuery({
    queryKey: ['assignments', 'active-years', department?.id],
    queryFn: async () => {
      const info = await assignmentsApi.activeYears(department!.id);
      return [...info].sort((a, b) => b.year - a.year);
    },
    enabled: department !== undefined,
  });

  const activeYear = selectedYear ?? years.data?.find((y) => y.year === globalYear)?.year ?? years.data?.[0]?.year;

  return (
    <>
      <PageHeader title="Úkoly po termínu" subtitle="Nesplněné úkoly po termínu podle období a celků." />

      <QueryStateGate isPending={departmentPending || years.isPending} error={years.error}>
        {years.data?.length === 0 ? (
          <Alert severity="info">V současné době nejsou k dispozici žádná aktivní období s úkoly.</Alert>
        ) : (
          <>
            <Tabs
              value={activeYear ?? false}
              onChange={(_, value) => setSelectedYear(value)}
              sx={{ mb: 3, borderBottom: 1, borderColor: 'divider' }}
              variant="scrollable"
            >
              {years.data?.map((info) => (
                <Tab
                  key={info.year}
                  value={info.year}
                  label={<YearTabLabel year={info.year} totalUnclosed={info.totalUnclosed} />}
                />
              ))}
            </Tabs>
            {department && activeYear !== undefined && (
              <YearContent key={activeYear} year={activeYear} departmentId={department.id} />
            )}
          </>
        )}
      </QueryStateGate>
    </>
  );
}
