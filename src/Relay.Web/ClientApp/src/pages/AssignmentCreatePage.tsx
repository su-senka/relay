import { useEffect, useRef, useState } from 'react';
import BusinessIcon from '@mui/icons-material/Business';
import {
  Alert,
  Autocomplete,
  Button,
  Chip,
  FormControlLabel,
  Grid,
  MenuItem,
  Paper,
  Stack,
  Switch,
  TextField,
  Typography,
} from '@mui/material';
import { useMutation, useQuery } from '@tanstack/react-query';
import { Link, useNavigate, useSearchParams } from 'react-router';
import { useUser } from '../auth/useUser';
import { reservationsApi } from '../api/clients/admin';
import { assignmentsApi } from '../api/clients/assignments';
import { categoriesApi, sectionsLookupApi, positionsApi, tagsApi } from '../api/clients/lookups';
import { departmentsApi } from '../api/clients/departments';
import type { SectionLookup, PositionLookup, PersonRef, ReservationItem, TagLookup, DepartmentResponse } from '../api/contracts';
import { ApiError } from '../api/http';
import { PageHeader } from '../components/PageHeader';
import { PersonPicker } from '../components/PersonPicker';
import { QueryStateGate } from '../components/QueryStateGate';
import { RichTextEditor } from '../components/RichTextEditor';
import { useChosenDepartment } from '../context/department';
import { useSelectedYear } from '../context/year';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { currentYear, dateOnly, formatAssignmentCode, formatDate, toDateInputValue } from '../lib/format';

function parsePositiveInt(raw: string | null): number | null {
  if (raw === null) return null;
  const value = Number(raw);
  return Number.isInteger(value) && value > 0 ? value : null;
}


export function AssignmentCreatePage() {
  const navigate = useNavigate();
  const [searchParams] = useSearchParams();
  const parentId = parsePositiveInt(searchParams.get('parentId'));

  const { data: department, isPending: departmentPending } = useChosenDepartment();
  const { data: user } = useUser();
  useDocumentTitle(parentId !== null ? 'Nový podřízený úkol' : 'Nový úkol');

  const parent = useQuery({
    queryKey: ['assignments', 'detail', parentId],
    queryFn: () => assignmentsApi.detail(parentId!),
    enabled: parentId !== null,
  });

  const categories = useQuery({
    queryKey: ['categories', department?.id],
    queryFn: () => categoriesApi.forDepartment(department!.id),
    enabled: department !== undefined,
  });
  const sections = useQuery({
    queryKey: ['sections', department?.id],
    queryFn: () => sectionsLookupApi.forDepartment(department!.id),
    enabled: department !== undefined,
  });
  const tags = useQuery({ queryKey: ['tags'], queryFn: tagsApi.all });
  const positions = useQuery({
    queryKey: ['positions', department?.id],
    queryFn: () => positionsApi.forDepartment(department!.id),
    enabled: department !== undefined,
  });

  
  const { year: globalYear } = useSelectedYear();
  const years = [...new Set([globalYear, currentYear, currentYear + 1])].sort((a, b) => a - b);

  const [name, setName] = useState('');
  const [description, setDescription] = useState('');
  const [year, setYear] = useState(globalYear);
  const [dateStarted, setDateStarted] = useState(toDateInputValue(new Date()));
  const [dateDue, setDateDue] = useState('');
  const [categoryId, setCategoryId] = useState<number | ''>('');
  const [selectedSections, setSelectedSections] = useState<SectionLookup[]>([]);
  const [position, setPosition] = useState<PositionLookup | null>(null);
  const [solvers, setSolvers] = useState<PersonRef[]>([]);
  const [coworkers, setCoworkers] = useState<PersonRef[]>([]);
  const [informed, setInformed] = useState<PersonRef[]>([]);
  const [selectedTags, setSelectedTags] = useState<(TagLookup | string)[]>([]);

  
  const [addCodeAutomatically, setAddCodeAutomatically] = useState(true);
  const [selectedReservation, setSelectedReservation] = useState<ReservationItem | null>(null);

  
  const [shareWithDepartments, setShareWithDepartments] = useState(false);
  const [extraDepartments, setExtraDepartments] = useState<DepartmentResponse[]>([]);
  const [departmentToAdd, setDepartmentToAdd] = useState<DepartmentResponse | null>(null);

  const effectiveYear = parent.data ? parent.data.year : year;

  const reservations = useQuery({
    queryKey: ['reservations', department?.id, effectiveYear],
    queryFn: () => reservationsApi.list(department!.id, effectiveYear),
    enabled: department !== undefined && parentId === null && !addCodeAutomatically,
  });
  const freeReservations = (reservations.data ?? []).filter((r) => r.assignmentId === null);

  const isSuperAdmin = user?.isSuperAdmin ?? false;
  const allDepartments = useQuery({
    queryKey: ['departments', 'all'],
    queryFn: departmentsApi.searchAll,
    enabled: parentId === null && isSuperAdmin,
    staleTime: 60_000,
  });
  const availableDepartmentsToAdd = (allDepartments.data ?? []).filter(
    (u) => u.id !== department?.id && !extraDepartments.some((eu) => eu.id === u.id),
  );

  const handleAddCodeAutoChange = (auto: boolean) => {
    setAddCodeAutomatically(auto);
    if (auto) setSelectedReservation(null);
  };

  const handleShareChange = (share: boolean) => {
    setShareWithDepartments(share);
    if (!share) {
      setExtraDepartments([]);
      setDepartmentToAdd(null);
    }
    
    if (share) setAddCodeAutomatically(false);
  };

  const handleYearChange = (newYear: number) => {
    setYear(newYear);
    setSelectedReservation(null);
  };

  
  
  const sectionsInherited = useRef(false);
  useEffect(() => {
    if (parent.data && !sectionsInherited.current) {
      sectionsInherited.current = true;
      setSelectedSections(parent.data.sections.map((c) => ({ id: c.id, name: c.milName })));
    }
  }, [parent.data]);

  const managerPerson = position?.manager ? [position.manager] : [];

  const createMutation = useMutation({
    mutationFn: () =>
      assignmentsApi.create({
        percentFinished: 0,
        dateStarted,
        parentId,
        year: effectiveYear,
        level: parent.data ? parent.data.level + 1 : 1,
        name: name.trim(),
        dateOfExpectedCompletion: dateDue,
        categoryId: categoryId === '' ? null : categoryId,
        description,
        sectionIds: selectedSections.map((c) => c.id),
        position:
          position && position.manager
            ? { id: position.id, managerGuid: position.manager.guid }
            : null,
        solverGuids: solvers.map((p) => p.guid),
        coworkersGuids: coworkers.map((p) => p.guid),
        informedGuids: informed.map((p) => p.guid),
        departmentIds:
          parentId === null && shareWithDepartments
            ? [department!.id, ...extraDepartments.map((u) => u.id)]
            : [department!.id],
        reservedNumberGuid:
          parentId === null && !addCodeAutomatically && selectedReservation
            ? selectedReservation.guid
            : undefined,
        tags: selectedTags.map((tag) =>
          typeof tag === 'string' ? { id: 0, name: tag } : { id: tag.id, name: tag.name },
        ),
      }),
    onSuccess: (response) => navigate(`/assignments/${response.id}`),
  });

  
  
  const validationError = (() => {
    if (name.trim() === '') return 'Vyplňte název úkolu.';
    if (solvers.length === 0) return 'Vyberte alespoň jednu odpovědnou osobu.';
    if (selectedSections.length === 0) return 'Vyberte alespoň jeden celek.';
    if (dateDue === '') return 'Vyplňte datum splnění.';
    if (dateDue < dateStarted) return 'Datum splnění nesmí předcházet datu zahájení.';
    if (parentId === null && !addCodeAutomatically && selectedReservation === null)
      return 'Vyberte rezervované číslo.';
    if (parent.data) {
      const parentStart = dateOnly(parent.data.dateStarted);
      const parentDue = dateOnly(parent.data.dateOfExpectedCompletion);
      if (dateStarted < parentStart) {
        return `Datum zahájení nesmí předcházet zahájení nadřízeného úkolu (${formatDate(parent.data.dateStarted)}).`;
      }
      if (dateDue > parentDue) {
        return `Datum splnění nesmí překročit termín nadřízeného úkolu (${formatDate(parent.data.dateOfExpectedCompletion)}).`;
      }
    }
    return null;
  })();

  const submitError =
    createMutation.error instanceof ApiError
      ? createMutation.error.message
      : createMutation.isError
        ? 'Úkol se nepodařilo vytvořit. Zkuste to prosím znovu.'
        : null;

  return (
    <>
      <PageHeader
        title={parentId !== null ? 'Nový podřízený úkol' : 'Nový úkol'}
        subtitle={
          parent.data ? `Nadřízený úkol: ${formatAssignmentCode(parent.data.code)} — ${parent.data.name}` : undefined
        }
      />

      <QueryStateGate isPending={departmentPending || (parentId !== null && parent.isPending)} error={parent.error}>
        <Paper variant="outlined" sx={{ p: 3, maxWidth: 900 }}>
          <Stack spacing={2.5}>
            {}
            {parentId === null && isSuperAdmin && (
              <Paper variant="outlined" sx={{ p: 2 }}>
                <FormControlLabel
                  control={
                    <Switch
                      checked={shareWithDepartments}
                      onChange={(e) => handleShareChange(e.target.checked)}
                    />
                  }
                  label="Sdílet úkol s jiným útvarem"
                />
                {shareWithDepartments && (
                  <Stack spacing={1} sx={{ mt: 1 }}>
                    <Typography variant="caption" color="text.secondary">
                      Pokud chcete vytvořit společný úkol, je potřeba, aby na všech stranách bylo
                      rezervované stejné číslo!
                    </Typography>
                    <Stack direction="row" spacing={1} alignItems="center">
                      <Autocomplete
                        size="small"
                        sx={{ flexGrow: 1 }}
                        options={availableDepartmentsToAdd}
                        value={departmentToAdd}
                        onChange={(_, v) => setDepartmentToAdd(v)}
                        getOptionLabel={(u) => `${u.code} — ${u.departmentName}`}
                        isOptionEqualToValue={(a, b) => a.id === b.id}
                        renderInput={(params) => (
                          <TextField {...params} label="Přidat útvar" placeholder="Vyberte útvar" />
                        )}
                      />
                      <Button
                        variant="contained"
                        size="small"
                        disabled={departmentToAdd === null}
                        onClick={() => {
                          if (departmentToAdd) {
                            setExtraDepartments((prev) => [...prev, departmentToAdd]);
                            setDepartmentToAdd(null);
                          }
                        }}
                      >
                        Přidat
                      </Button>
                    </Stack>
                    <Stack direction="row" flexWrap="wrap" gap={0.5}>
                      <Chip
                        size="small"
                        icon={<BusinessIcon />}
                        label={department?.code}
                        title="Vlastní útvar (nelze odebrat)"
                      />
                      {extraDepartments.map((eu) => (
                        <Chip
                          key={eu.id}
                          size="small"
                          icon={<BusinessIcon />}
                          label={eu.code}
                          onDelete={() => setExtraDepartments((prev) => prev.filter((u) => u.id !== eu.id))}
                        />
                      ))}
                    </Stack>
                  </Stack>
                )}
              </Paper>
            )}

            {}
            {parentId === null && (
              <Paper variant="outlined" sx={{ p: 2 }}>
                <FormControlLabel
                  control={
                    <Switch
                      checked={addCodeAutomatically}
                      disabled={shareWithDepartments}
                      onChange={(e) => handleAddCodeAutoChange(e.target.checked)}
                    />
                  }
                  label="Přiřadit číslo automaticky"
                />
                {!addCodeAutomatically && (
                  <TextField
                    select
                    fullWidth
                    required
                    size="small"
                    label="Rezervované číslo"
                    sx={{ mt: 1 }}
                    value={selectedReservation?.guid ?? ''}
                    onChange={(e) =>
                      setSelectedReservation(
                        freeReservations.find((r) => r.guid === e.target.value) ?? null,
                      )
                    }
                  >
                    {reservations.isPending && (
                      <MenuItem disabled value="">
                        Načítám…
                      </MenuItem>
                    )}
                    {reservations.isSuccess && freeReservations.length === 0 && (
                      <MenuItem disabled value="">
                        Žádná volná rezervace pro rok {effectiveYear}
                      </MenuItem>
                    )}
                    {freeReservations.map((r) => (
                      <MenuItem key={r.guid} value={r.guid}>
                        {String(r.number).padStart(3, '0')}
                        {r.note ? ` — ${r.note}` : ''}
                      </MenuItem>
                    ))}
                  </TextField>
                )}
              </Paper>
            )}

            <TextField
              label="Název"
              required
              value={name}
              onChange={(e) => setName(e.target.value)}
              size="small"
            />
            <RichTextEditor
              label="Znění úkolu"
              value={description}
              onChange={setDescription}
            />

            <Grid container spacing={2}>
              <Grid size={{ xs: 6, sm: 3 }}>
                <TextField
                  select
                  fullWidth
                  size="small"
                  label="Rok úkolu"
                  value={effectiveYear}
                  disabled={parentId !== null}
                  onChange={(e) => handleYearChange(Number(e.target.value))}
                >
                  {[...new Set([...years, effectiveYear])].map((y) => (
                    <MenuItem key={y} value={y}>
                      {y}
                    </MenuItem>
                  ))}
                </TextField>
              </Grid>
              <Grid size={{ xs: 6, sm: 3 }}>
                <TextField
                  fullWidth
                  size="small"
                  type="date"
                  label="Datum zahájení"
                  value={dateStarted}
                  onChange={(e) => setDateStarted(e.target.value)}
                  slotProps={{ inputLabel: { shrink: true } }}
                />
              </Grid>
              <Grid size={{ xs: 6, sm: 3 }}>
                <TextField
                  fullWidth
                  required
                  size="small"
                  type="date"
                  label="Datum splnění"
                  value={dateDue}
                  onChange={(e) => setDateDue(e.target.value)}
                  slotProps={{ inputLabel: { shrink: true } }}
                />
              </Grid>
              <Grid size={{ xs: 6, sm: 3 }}>
                <TextField
                  select
                  fullWidth
                  size="small"
                  label="Kategorie"
                  value={categoryId}
                  onChange={(e) => setCategoryId(e.target.value === '' ? '' : Number(e.target.value))}
                >
                  <MenuItem value="">Bez kategorie</MenuItem>
                  {categories.data?.map((category) => (
                    <MenuItem key={category.id} value={category.id}>
                      {category.name}
                    </MenuItem>
                  ))}
                </TextField>
              </Grid>
            </Grid>

            <Autocomplete
              multiple
              size="small"
              options={sections.data ?? []}
              value={selectedSections}
              onChange={(_, value) => setSelectedSections(value)}
              getOptionLabel={(section) => section.name}
              isOptionEqualToValue={(a, b) => a.id === b.id}
              renderInput={(params) => <TextField {...params} label="Výběr celků" required />}
            />

            <Autocomplete
              size="small"
              options={positions.data ?? []}
              value={position}
              onChange={(_, value) => setPosition(value)}
              getOptionLabel={(mf) =>
                `${mf.abbreviation} — ${mf.positionName}${mf.manager ? ` (${mf.manager.displayName})` : ''}`
              }
              isOptionEqualToValue={(a, b) => a.id === b.id}
              renderInput={(params) => <TextField {...params} label="Zadavatel (funkce)" />}
            />

            <PersonPicker
              label="Odpovědné osoby"
              value={solvers}
              onChange={setSolvers}
              excluded={[...coworkers, ...informed, ...managerPerson]}
            />
            <PersonPicker
              label="Součinnost"
              value={coworkers}
              onChange={setCoworkers}
              excluded={[...solvers, ...informed, ...managerPerson]}
            />
            <PersonPicker
              label="Informovaní"
              value={informed}
              onChange={setInformed}
              excluded={[...solvers, ...coworkers, ...managerPerson]}
            />

            <Autocomplete
              multiple
              freeSolo
              size="small"
              options={tags.data ?? []}
              value={selectedTags}
              onChange={(_, value) => setSelectedTags(value)}
              getOptionLabel={(tag) => (typeof tag === 'string' ? tag : tag.name)}
              renderValue={(value, getItemProps) =>
                value.map((tag, index) => (
                  <Chip
                    {...getItemProps({ index })}
                    key={typeof tag === 'string' ? tag : tag.id}
                    size="small"
                    label={typeof tag === 'string' ? tag : tag.name}
                  />
                ))
              }
              renderInput={(params) => (
                <TextField {...params} label="Štítky" helperText="Novým štítkem potvrďte Enterem." />
              )}
            />

            {submitError !== null && <Alert severity="error">{submitError}</Alert>}
            {validationError !== null && <Alert severity="info">{validationError}</Alert>}

            <Stack direction="row" spacing={2} justifyContent="flex-end">
              <Button component={Link} to={parentId !== null ? `/assignments/${parentId}` : '/assignments'}>
                Zrušit
              </Button>
              <Button
                variant="contained"
                disabled={validationError !== null || createMutation.isPending}
                onClick={() => createMutation.mutate()}
              >
                {createMutation.isPending ? 'Vytvářím…' : 'Vytvořit úkol'}
              </Button>
            </Stack>
          </Stack>
        </Paper>
      </QueryStateGate>
    </>
  );
}
