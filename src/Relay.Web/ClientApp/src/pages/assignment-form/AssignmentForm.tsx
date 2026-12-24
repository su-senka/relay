import { useState } from 'react';
import { Link } from 'react-router';
import {
  Alert,
  Autocomplete,
  Box,
  Button,
  Chip,
  Grid,
  MenuItem,
  Stack,
  TextField,
  Typography,
} from '@mui/material';
import { useQueries, useQuery } from '@tanstack/react-query';
import { reservationsApi } from '../../api/clients/admin';
import { categoriesApi, sectionsLookupApi, positionsApi, tagsApi } from '../../api/clients/lookups';
import { departmentsApi } from '../../api/clients/departments';
import type { AssignmentDetail, SectionLookup, DepartmentResponse } from '../../api/contracts';
import { FormActions } from '../../components/FormActions';
import { PersonPicker } from '../../components/PersonPicker';
import { SinglePersonPicker } from '../../components/SinglePersonPicker';
import { RichTextEditor } from '../../components/RichTextEditor';
import { SettingsGroup, SwitchRow } from '../../components/SettingsGroup';
import { Surface } from '../../components/Surface';
import { useShake } from '../../hooks/useShake';
import { useUnsavedChanges } from '../../hooks/useUnsavedChanges';
import { departmentOptionLabel } from '../../lib/format';
import { fieldOrder, fingerprint, validate, type SectionDepartment, type FieldName, type FormValues } from './formModel';
import { PendingAttachments } from './PendingAttachments';

const fieldId = (name: FieldName) => `field-${name}`;
const departmentLabel = (u: SectionDepartment) => u.abbreviation || String(u.code);

/**
 * Past 10 selected chips the field stops growing and scrolls:
 * about three rows of small chips. The text input sticks to the bottom so typing stays visible.
 */
const chipCap = (count: number) =>
  count > 10
    ? {
        '& .MuiAutocomplete-inputRoot': { maxHeight: '7.5rem', overflowY: 'auto' },
        '& .MuiAutocomplete-input': { position: 'sticky', bottom: 0, bgcolor: 'background.paper' },
      }
    : undefined;

/** One readable column: wide enough for three date-sized fields in a row. */
const FORM_WIDTH = 760;

/** The detail page's centred column. The form starts where the detail's content starts. */
export const PAGE_WIDTH = 1240;

/**
 * A new task or sub-task; an existing one is edited in place on its detail page. Fields come in groups people think in (the task, its dates, the people, where it
 * belongs, numbering), errors appear inline under their field after the first attempt to save (all
 * of them, the first one focused), Cancel / Save stay pinned to the bottom of the window, and
 * leaving with unsaved changes asks first.
 */
export function AssignmentForm({
  departmentId,
  initial,
  parent = null,
  topLevel,
  depth,
  years = [],
  canShare = false,
  currentDepartment,
  sectionDepartments,
  submitLabel,
  pendingLabel,
  cancelTo,
  submitError,
  onSubmit,
}: {
  departmentId: number;
  initial: FormValues;
  parent?: AssignmentDetail | null;
  /** Level 1 (no parent): position holder instead of a Responsible person. */
  topLevel: boolean;
  /** 1 = top level; shown in the first section's title. */
  depth: number;
  /** Years a new top-level assignment can be filed under. */
  years?: number[];
  /** Super administrators can share a new top-level assignment with other departments. */
  canShare?: boolean;
  currentDepartment?: DepartmentResponse;
  /** departments whose sections can be picked, the task's own first. A new shared task adds the ones being shared with. */
  sectionDepartments: SectionDepartment[];
  submitLabel: string;
  pendingLabel: string;
  cancelTo: string;
  submitError: string | null;
  /**
   * Creates; resolves when done, rejects to keep the form open. `files` are the attachments
   * picked, to upload once the task exists.
   */
  onSubmit: (values: FormValues, options: { files: File[] }) => Promise<unknown>;
}) {
  const [values, setValues] = useState(initial);
  const [attempted, setAttempted] = useState(false);
  const [pending, setPending] = useState(false);
  const [files, setFiles] = useState<File[]>([]);
  const set = (patch: Partial<FormValues>) => setValues((v) => ({ ...v, ...patch }));

  const topLevelCreate = parent === null;
  const errors = validate(values, { topLevelCreate, parent });
  const shown = attempted ? errors : {};
  const dirty = fingerprint(values) !== fingerprint(initial) || files.length > 0;
  const guard = useUnsavedChanges(dirty && !pending);

  const categories = useQuery({ queryKey: ['categories', departmentId], queryFn: () => categoriesApi.forDepartment(departmentId), staleTime: 5 * 60_000 });
  const pickDepartments: SectionDepartment[] = [
    ...sectionDepartments,
    ...(topLevelCreate && values.share ? values.extraDepartments.filter((u) => !sectionDepartments.some((c) => c.id === u.id)) : []),
  ];
  const departmentById = new Map(pickDepartments.map((u) => [u.id, u]));
  const sectionQueries = useQueries({
    queries: pickDepartments.map((u) => ({
      queryKey: ['sections', u.id],
      queryFn: () => sectionsLookupApi.forDepartment(u.id),
      staleTime: 5 * 60_000,
    })),
  });
  // Grouped by department in the order above, by name within it.
  const sectionOptions: SectionLookup[] = pickDepartments.flatMap((u, i) =>
    (sectionQueries[i]?.data ?? [])
      .map((c) => ({ id: c.id, name: c.name, departmentId: u.id }))
      .sort((a, b) => a.name.localeCompare(b.name, 'en')),
  );
  const sectionLabel = (c: SectionLookup) => {
    const u = c.departmentId === undefined ? undefined : departmentById.get(c.departmentId);
    return u ? `${departmentLabel(u)}: ${c.name}` : c.name;
  };
  const tags = useQuery({ queryKey: ['tags'], queryFn: tagsApi.all, staleTime: 5 * 60_000 });
  const positions = useQuery({
    queryKey: ['positions', departmentId],
    queryFn: () => positionsApi.forDepartment(departmentId),
    staleTime: 5 * 60_000,
  });
  const reservations = useQuery({
    queryKey: ['reservations', departmentId, values.year],
    queryFn: () => reservationsApi.list(departmentId, values.year),
    enabled: topLevelCreate && !values.autoNumber,
  });
  const freeReservations = (reservations.data ?? []).filter((r) => r.assignmentId === null);
  const allDepartments = useQuery({
    queryKey: ['departments', 'all'],
    queryFn: departmentsApi.all,
    enabled: topLevelCreate && canShare && values.share,
    staleTime: 60_000,
  });
  const [departmentToAdd, setDepartmentToAdd] = useState<DepartmentResponse | null>(null);
  const saveShake = useShake<HTMLButtonElement>();
  const departmentsToAdd = (allDepartments.data ?? []).filter((u) => u.id !== departmentId && !values.extraDepartments.some((x) => x.id === u.id));

  const submit = async () => {
    if (Object.keys(errors).length > 0) {
      setAttempted(true);
      saveShake.shake();
      const first = fieldOrder.find((f) => errors[f]);
      if (first) requestAnimationFrame(() => document.getElementById(fieldId(first))?.focus());
      return;
    }
    setPending(true);
    guard.allowLeave();
    try {
      await onSubmit(values, { files });
    } catch {
      guard.guardAgain();
    } finally {
      setPending(false);
    }
  };

  return (
    <Box>
      <Box sx={{ maxWidth: PAGE_WIDTH, mx: 'auto' }}>
        <Stack spacing={2.5} sx={{ maxWidth: FORM_WIDTH }}>
          <Surface title={`Level ${depth} task`}>
            <Stack spacing={2}>
              <TextField
                id={fieldId('name')}
                label="Name"
                required
                fullWidth
                value={values.name}
                onChange={(e) => set({ name: e.target.value })}
                error={!!shown.name}
                helperText={shown.name}
              />
              <RichTextEditor label="Description" value={values.description} onChange={(description) => set({ description })} />
            </Stack>
          </Surface>

          <Surface title="Dates">
            <Stack spacing={2.5}>
              <Grid container spacing={2}>
                {topLevelCreate && (
                  <Grid size={{ xs: 12, sm: 4 }}>
                    <TextField
                      select
                      fullWidth
                      label="Year"
                      value={values.year}
                      onChange={(e) => {
                        const year = Number(e.target.value);
                        // A still-default deadline (31.12.) moves with the year.
                        set({
                          year,
                          reservation: null,
                          ...(values.dateDue === `${values.year}-12-31` && { dateDue: `${year}-12-31` }),
                        });
                      }}
                    >
                      {[...new Set([...years, values.year])].sort((a, b) => a - b).map((y) => (
                        <MenuItem key={y} value={y}>
                          {y}
                        </MenuItem>
                      ))}
                    </TextField>
                  </Grid>
                )}
                <Grid size={{ xs: 12, sm: 4 }}>
                  <TextField
                    fullWidth
                    type="date"
                    label="Start"
                    value={values.dateStarted}
                    onChange={(e) => set({ dateStarted: e.target.value })}
                    slotProps={{ inputLabel: { shrink: true } }}
                  />
                </Grid>
                <Grid size={{ xs: 12, sm: 4 }}>
                  <TextField
                    id={fieldId('dateDue')}
                    fullWidth
                    required
                    type="date"
                    label="Deadline"
                    value={values.dateDue}
                    onChange={(e) => set({ dateDue: e.target.value })}
                    error={!!shown.dateDue}
                    helperText={shown.dateDue}
                    slotProps={{ inputLabel: { shrink: true } }}
                  />
                </Grid>
              </Grid>
            </Stack>
          </Surface>

          <Surface title="People">
            <Stack spacing={2}>
              {topLevel ? (
                <Autocomplete
                  options={positions.data ?? []}
                  value={values.position}
                  onChange={(_, position) => set({ position })}
                  getOptionLabel={(mf) => `${mf.abbreviation} — ${mf.positionName}${mf.manager ? ` (${mf.manager.displayName})` : ''}`}
                  isOptionEqualToValue={(a, b) => a.id === b.id}
                  noOptionsText="The department has no positions."
                  renderInput={(params) => <TextField {...params} label="Responsible" />}
                />
              ) : (
                // May also be the Solver, so nobody is excluded here.
                <SinglePersonPicker
                  size="medium"
                  label="Responsible"
                  value={values.responsible}
                  onChange={(responsible) => set({ responsible })}
                  helperText="Approves the task once it's submitted for review."
                />
              )}
              <SinglePersonPicker
                id={fieldId('solvers')}
                size="medium"
                label="Solver"
                required
                value={values.solvers[0] ?? null}
                onChange={(solver) => set({ solvers: solver ? [solver] : [] })}
                excluded={[...values.coworkers, ...values.informed]}
                error={shown.solvers}
              />
              <PersonPicker
                label="Coworker"
                value={values.coworkers}
                onChange={(coworkers) => set({ coworkers })}
                excluded={[...values.solvers, ...values.informed]}
              />
              <PersonPicker
                label="Informed"
                value={values.informed}
                onChange={(informed) => set({ informed })}
                excluded={[...values.solvers, ...values.coworkers]}
              />
            </Stack>
          </Surface>

          <Surface title="Classification">
            <Stack spacing={2}>
              <Autocomplete
                multiple
                options={sectionOptions}
                value={values.sections}
                onChange={(_, list) => set({ sections: list })}
                getOptionLabel={sectionLabel}
                groupBy={(c) => {
                  const u = c.departmentId === undefined ? undefined : departmentById.get(c.departmentId);
                  return u ? departmentLabel(u) : '';
                }}
                renderOption={({ key, ...props }, c) => (
                  <li key={key} {...props}>
                    {c.name}
                  </li>
                )}
                isOptionEqualToValue={(a, b) => a.id === b.id}
                sx={chipCap(values.sections.length)}
                noOptionsText="Nothing found"
                renderInput={(params) => (
                  <TextField
                    {...params}
                    id={fieldId('sections')}
                    label="Sections"
                    required
                    error={!!shown.sections}
                    helperText={shown.sections ?? (parent ? 'Taken from the parent task.' : undefined)}
                  />
                )}
              />
              <TextField
                select
                fullWidth
                label="Category"
                value={values.categoryId}
                onChange={(e) => set({ categoryId: e.target.value === '' ? '' : Number(e.target.value) })}
              >
                <MenuItem value="">No category</MenuItem>
                {categories.data?.map((c) => (
                  <MenuItem key={c.id} value={c.id}>
                    {c.name}
                  </MenuItem>
                ))}
              </TextField>
              <Autocomplete
                multiple
                freeSolo
                options={tags.data ?? []}
                value={values.tags}
                sx={chipCap(values.tags.length)}
                onChange={(_, list) => set({ tags: list })}
                getOptionLabel={(tag) => (typeof tag === 'string' ? tag : tag.name)}
                renderValue={(list, getItemProps) =>
                  list.map((tag, index) => (
                    <Chip {...getItemProps({ index })} key={typeof tag === 'string' ? tag : tag.id} size="small" label={typeof tag === 'string' ? tag : tag.name} />
                  ))
                }
                renderInput={(params) => <TextField {...params} label="Tags" helperText="Press Enter to add a new tag." />}
              />
            </Stack>
          </Surface>

          {topLevelCreate && (
            <Surface title="Numbering">
              <SettingsGroup>
                <SwitchRow
                  label="Assign a number automatically"
                  description="The task gets your department's next free number, even when shared."
                  checked={values.autoNumber}
                  onChange={(autoNumber) => set({ autoNumber, reservation: autoNumber ? null : values.reservation })}
                >
                  {!values.autoNumber && (
                    <TextField
                      id={fieldId('reservation')}
                      select
                      fullWidth
                      required
                      label="Reserved number"
                      value={values.reservation?.guid ?? ''}
                      onChange={(e) => set({ reservation: freeReservations.find((r) => r.guid === e.target.value) ?? null })}
                      error={!!shown.reservation}
                      helperText={shown.reservation}
                    >
                      {reservations.isPending && (
                        <MenuItem disabled value="">
                          Loading…
                        </MenuItem>
                      )}
                      {reservations.isSuccess && freeReservations.length === 0 && (
                        <MenuItem disabled value="">
                          No free reservation for {values.year}.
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
                </SwitchRow>
                {canShare && (
                  <SwitchRow
                    label="Share with another department"
                    description="The added departments see the task too. The number and reservation stay your department's."
                    checked={values.share}
                    onChange={(share) =>
                      set(
                        share
                          ? { share: true }
                          : {
                              share: false,
                              extraDepartments: [],
                              sections: values.sections.filter((c) => !values.extraDepartments.some((u) => u.id === c.departmentId)),
                            },
                      )
                    }
                  >
                    {values.share && (
                      <Stack spacing={1}>
                        <Stack direction="row" spacing={1} sx={{
                          alignItems: 'center'
                        }}>
                          <Autocomplete
                            sx={{ flexGrow: 1 }}
                            options={departmentsToAdd}
                            value={departmentToAdd}
                            onChange={(_, u) => setDepartmentToAdd(u)}
                            getOptionLabel={departmentOptionLabel}
                            isOptionEqualToValue={(a, b) => a.id === b.id}
                            renderInput={(params) => <TextField {...params} label="Add department" />}
                          />
                          <Button
                            disabled={departmentToAdd === null}
                            onClick={() => {
                              if (departmentToAdd) {
                                set({ extraDepartments: [...values.extraDepartments, departmentToAdd] });
                                setDepartmentToAdd(null);
                              }
                            }}
                            sx={{ bgcolor: 'action.hover', color: 'text.primary', px: 1.75 }}
                          >
                            Add
                          </Button>
                        </Stack>
                        <Stack
                          direction="row"
                          sx={{
                            flexWrap: 'wrap',
                            gap: 0.5
                          }}>
                          {currentDepartment && <Chip size="small" label={currentDepartment.abbreviation || currentDepartment.code} title="Own department" />}
                          {values.extraDepartments.map((u) => (
                            <Chip
                              key={u.id}
                              size="small"
                              label={u.abbreviation || u.code}
                              // The department's sections go with it.
                              onDelete={() =>
                                set({
                                  extraDepartments: values.extraDepartments.filter((x) => x.id !== u.id),
                                  sections: values.sections.filter((c) => c.departmentId !== u.id),
                                })
                              }
                            />
                          ))}
                        </Stack>
                      </Stack>
                    )}
                  </SwitchRow>
                )}
              </SettingsGroup>
            </Surface>
          )}

          <PendingAttachments files={files} onChange={setFiles} disabled={pending} />

          {submitError && <Alert severity="error">{submitError}</Alert>}
          {attempted && Object.keys(errors).length > 0 && (
            <Typography variant="body2" sx={{ color: (t) => t.app.data.danger }} role="alert">
              Please fix the highlighted fields.
            </Typography>
          )}
        </Stack>
      </Box>

      <FormActions maxWidth={FORM_WIDTH} pageWidth={PAGE_WIDTH}>
        <Button component={Link} to={cancelTo} color="inherit">
          Cancel
        </Button>
        <Button
          ref={saveShake.ref}
          className="relay-motion"
          variant="contained"
          onClick={() => submit()}
          onAnimationEnd={saveShake.onAnimationEnd}
          disabled={pending}
          sx={saveShake.sx}
        >
          {pending ? pendingLabel : submitLabel}
        </Button>
      </FormActions>

      {guard.dialog}
    </Box>
  );
}
