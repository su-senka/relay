import { useState } from 'react';
import {
  Alert,
  Autocomplete,
  Button,
  Chip,
  Grid,
  MenuItem,
  Paper,
  Slider,
  Stack,
  TextField,
  Typography,
} from '@mui/material';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Link, useNavigate, useParams } from 'react-router';
import { assignmentsApi } from '../api/clients/assignments';
import { categoriesApi, sectionsLookupApi, positionsApi, tagsApi } from '../api/clients/lookups';
import {
  AssignmentState,
  type AssignmentDetail,
  type SectionLookup,
  type PositionLookup,
  type PersonRef,
  type TagLookup,
} from '../api/contracts';
import { ApiError } from '../api/http';
import { PageHeader } from '../components/PageHeader';
import { PersonPicker } from '../components/PersonPicker';
import { QueryStateGate } from '../components/QueryStateGate';
import { RichTextEditor } from '../components/RichTextEditor';
import { useChosenDepartment } from '../context/department';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { dateOnly, formatAssignmentCode, stateLabels } from '../lib/format';

function editErrorMessage(error: unknown): string {
  if (error instanceof ApiError) {
    if (error.status === 409) {
      return 'Úkol mezitím upravil někdo jiný. Načtěte stránku znovu a proveďte změny nad aktuální verzí.';
    }
    if (error.status === 422 || error.status === 400) {
      return error.message;
    }
  }
  return 'Úkol se nepodařilo uložit. Zkuste to prosím znovu.';
}


function EditAssignmentForm({ assignment, departmentId }: { assignment: AssignmentDetail; departmentId: number }) {
  const navigate = useNavigate();
  const queryClient = useQueryClient();

  const categories = useQuery({
    queryKey: ['categories', departmentId],
    queryFn: () => categoriesApi.forDepartment(departmentId),
  });
  const sections = useQuery({
    queryKey: ['sections', departmentId],
    queryFn: () => sectionsLookupApi.forDepartment(departmentId),
  });
  const tags = useQuery({ queryKey: ['tags'], queryFn: tagsApi.all });
  const positions = useQuery({
    queryKey: ['positions', departmentId],
    queryFn: () => positionsApi.forDepartment(departmentId),
  });

  const [name, setName] = useState(assignment.name);
  const [description, setDescription] = useState(assignment.description);
  const [state, setState] = useState<AssignmentState>(assignment.state);
  const [percent, setPercent] = useState(assignment.percentFinished);
  const [dateStarted, setDateStarted] = useState(dateOnly(assignment.dateStarted));
  const [dateDue, setDateDue] = useState(dateOnly(assignment.dateOfExpectedCompletion));
  const [categoryId, setCategoryId] = useState<number | ''>(assignment.category?.id ?? '');
  const [selectedSections, setSelectedSections] = useState<SectionLookup[]>(
    assignment.sections.map((c) => ({ id: c.id, name: c.milName })),
  );
  const [position, setPosition] = useState<PositionLookup | null>(
    assignment.owner
      ? {
          id: assignment.owner.id,
          abbreviation: assignment.owner.abbreviation,
          positionName: assignment.owner.fullName,
          manager: assignment.owner.person,
        }
      : null,
  );
  const [solvers, setSolvers] = useState<PersonRef[]>(assignment.solverList);
  const [coworkers, setCoworkers] = useState<PersonRef[]>(assignment.coworkers);
  const [informed, setInformed] = useState<PersonRef[]>(assignment.informed);
  const [selectedTags, setSelectedTags] = useState<(TagLookup | string)[]>(assignment.tags);
  const [note, setNote] = useState('');

  const managerPerson = position?.manager ? [position.manager] : [];

  const updateMutation = useMutation({
    mutationFn: () => {
      const categoryName = categories.data?.find((c) => c.id === categoryId)?.name ?? '';
      return assignmentsApi.update({
        id: assignment.id,
        name: name.trim(),
        state,
        dateStarted,
        dateOfExpectedCompletion: dateDue,
        percentFinished: percent,
        category: categoryId === '' ? null : { id: categoryId, name: categoryName },
        managerOwner:
          position && position.manager
            ? {
                id: position.id,
                person: {
                  guid: position.manager.guid,
                  displayName: position.manager.displayName,
                },
                abbreviation: position.abbreviation,
              }
            : null,
        solverList: solvers.map((p) => ({ guid: p.guid, displayName: p.displayName })),
        description,
        newCoworkers: coworkers.map((p) => ({ guid: p.guid, displayName: p.displayName })),
        newInformed: informed.map((p) => ({ guid: p.guid, displayName: p.displayName })),
        newSections: selectedSections.map((c) => ({ id: c.id, name: c.name })),
        tags: selectedTags.map((tag) =>
          typeof tag === 'string' ? { id: 0, name: tag } : { id: tag.id, name: tag.name },
        ),
        note,
        rowVersion: assignment.rowVersion,
      });
    },
    onSuccess: async () => {
      
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['assignments'] }),
        queryClient.invalidateQueries({ queryKey: ['changes', assignment.id] }),
      ]);
      navigate(`/assignments/${assignment.id}`);
    },
  });

  const validationError = (() => {
    if (name.trim() === '') return 'Vyplňte název úkolu.';
    if (solvers.length === 0) return 'Vyberte alespoň jednu odpovědnou osobu.';
    if (selectedSections.length === 0) return 'Vyberte alespoň jeden celek.';
    if (dateDue === '') return 'Vyplňte datum splnění.';
    if (dateDue < dateStarted) return 'Datum splnění nesmí předcházet datu zahájení.';
    
    
    
    return null;
  })();

  
  
  const stateEditable = state === AssignmentState.Ongoing || state === AssignmentState.Canceled;

  return (
    <Paper variant="outlined" sx={{ p: 3, maxWidth: 900 }}>
      <Stack spacing={2.5}>
        <TextField label="Název" required value={name} onChange={(e) => setName(e.target.value)} size="small" />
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
              label="Stav"
              value={state}
              disabled={!stateEditable}
              onChange={(e) => setState(Number(e.target.value) as AssignmentState)}
            >
              {stateEditable
                ? [AssignmentState.Ongoing, AssignmentState.Canceled].map((value) => (
                    <MenuItem key={value} value={value}>
                      {stateLabels[value]}
                    </MenuItem>
                  ))
                : (
                    <MenuItem value={state}>{stateLabels[state]}</MenuItem>
                  )}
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

        <div>
          <Typography variant="body2" color="text.secondary" gutterBottom>
            Dokončení: {percent} %
          </Typography>
          <Slider
            value={percent}
            onChange={(_, value) => setPercent(value as number)}
            step={5}
            min={0}
            max={100}
            valueLabelDisplay="auto"
            sx={{ maxWidth: 400 }}
          />
        </div>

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

        <TextField
          label="Poznámka ke změně"
          value={note}
          onChange={(e) => setNote(e.target.value)}
          size="small"
          helperText="Zaznamená se do historie úkolu."
        />

        {updateMutation.isError && <Alert severity="error">{editErrorMessage(updateMutation.error)}</Alert>}
        {validationError !== null && <Alert severity="info">{validationError}</Alert>}

        <Stack direction="row" spacing={2} justifyContent="flex-end">
          <Button component={Link} to={`/assignments/${assignment.id}`}>
            Zrušit
          </Button>
          <Button
            variant="contained"
            disabled={validationError !== null || updateMutation.isPending}
            onClick={() => updateMutation.mutate()}
          >
            {updateMutation.isPending ? 'Ukládám…' : 'Uložit změny'}
          </Button>
        </Stack>
      </Stack>
    </Paper>
  );
}


export function AssignmentEditPage() {
  const { id } = useParams();
  const assignmentId = Number(id);
  const { data: department, isPending: departmentPending } = useChosenDepartment();
  useDocumentTitle('Úprava úkolu');

  const detail = useQuery({
    queryKey: ['assignments', 'detail', assignmentId],
    queryFn: () => assignmentsApi.detail(assignmentId),
    enabled: Number.isInteger(assignmentId),
  });

  return (
    <>
      <PageHeader
        title="Úprava úkolu"
        subtitle={detail.data ? `${formatAssignmentCode(detail.data.code)} — ${detail.data.name}` : undefined}
      />
      <QueryStateGate isPending={detail.isPending || departmentPending} error={detail.error}>
        {detail.data && department && (
          <EditAssignmentForm key={detail.data.id} assignment={detail.data} departmentId={department.id} />
        )}
      </QueryStateGate>
    </>
  );
}
