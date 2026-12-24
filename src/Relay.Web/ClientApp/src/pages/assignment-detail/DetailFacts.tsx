import { useState, type ReactNode } from 'react';
import AddIcon from '@mui/icons-material/Add';
import { Autocomplete, Box, Chip, IconButton, MenuItem, Popover, Slider, Stack, TextField, Tooltip, Typography } from '@mui/material';
import { useQueries, useQuery } from '@tanstack/react-query';
import { assignmentsApi } from '../../api/clients/assignments';
import { categoriesApi, sectionsLookupApi, positionsApi, tagsApi } from '../../api/clients/lookups';
import { AssignmentState, type AssignmentDetail, type SectionLookup, type TagLookup } from '../../api/contracts';
import { useToast } from '../../context/toast';
import { closedFactLabel, dateOnly, formatDate, stateLabels, departmentSectionGroups } from '../../lib/format';
import { DepartmentSections } from '../../components/DepartmentSections';
import { plural } from '../../lib/plural';
import { ownDepartmentFirst, scheduleError } from '../assignment-form/formModel';
import { EditableFact, Fact, InlineEditor } from './EditableFact';
import type { useInlineEdit } from './inlineEdit';

type Edit = ReturnType<typeof useInlineEdit>;
type Parent = Pick<AssignmentDetail, 'dateStarted' | 'dateOfExpectedCompletion'> | null | undefined;

const departmentLabel = (u: { abbreviation: string; code: number }) => u.abbreviation || String(u.code);
const byName = (x: string, y: string) => x.localeCompare(y, 'en');

/**
 * Details, each value editable in place for whoever may edit the task.
 * State and Completed join the facts for them; readers see both on the status line only.
 */
export function DetailFacts({
  assignment: a,
  parent,
  editable,
  edit,
  deadlineWords,
}: {
  assignment: AssignmentDetail;
  parent: Parent;
  editable: boolean;
  edit: Edit;
  deadlineWords: ReactNode;
}) {
  const isTopLevel = a.parentId === null;
  const on = <T,>(editor: T) => (editable ? editor : undefined);

  return (
    <Stack component="dl" spacing={1.5} sx={{ m: 0 }}>
      {editable && (
        <EditableFact label="State" editor={stateEditable(a) ? (close) => <StateEditor a={a} edit={edit} close={close} /> : undefined}>
          {stateLabels[a.state]}
          {!stateEditable(a) && (
            <Box component="span" sx={{ color: 'text.secondary' }}>
              {a.canceledByAncestor ? ' · the parent task is canceled' : ' · changes through review'}
            </Box>
          )}
        </EditableFact>
      )}
      {/* Started before Deadline, as in the quick view. */}
      <EditableFact label="Started" editor={on((close: () => void) => <DateEditor a={a} parent={parent} field="dateStarted" edit={edit} close={close} />)}>
        {formatDate(a.dateStarted)}
      </EditableFact>
      <EditableFact
        label="Deadline"
        editor={on((close: () => void) => <DateEditor a={a} parent={parent} field="dateOfExpectedCompletion" edit={edit} close={close} />)}
      >
        {formatDate(a.dateOfExpectedCompletion)}
        {deadlineWords}
      </EditableFact>
      {editable && (
        <EditableFact label="Progress" editor={percentEditable(a) ? (close) => <PercentEditor a={a} edit={edit} close={close} /> : undefined}>
          {a.percentFinished} %
          {!percentEditable(a) && (
            <Box component="span" sx={{ color: 'text.secondary' }}>
              {a.hasChildren ? ' · computed from sub-tasks' : ' · the task is waiting for review'}
            </Box>
          )}
        </EditableFact>
      )}
      {a.dateClosed && <Fact label={closedFactLabel(a.state)}>{formatDate(a.dateClosed)}</Fact>}
      <EditableFact label="Category" editor={on((close: () => void) => <CategoryEditor a={a} edit={edit} close={close} />)}>
        {a.category?.name ?? '–'}
      </EditableFact>
      {editable ? (
        <SectionsFact a={a} edit={edit} />
      ) : (
        <Fact label="Department: sections">
          <DepartmentSections a={a} />
        </Fact>
      )}
      {editable ? (
        <TagsFact a={a} edit={edit} />
      ) : (
        a.tags.length > 0 && (
          <Fact label="Tags">
            <Box component="span" sx={{ display: 'inline-flex', flexWrap: 'wrap', gap: 0.5, mt: 0.25 }}>
              {a.tags.map((tag) => (
                <Chip key={tag.id} size="small" label={tag.name} />
              ))}
            </Box>
          </Fact>
        )
      )}
      {/* Level 1 only; whoever holds the function is the Responsible under People. */}
      {isTopLevel && (a.position || editable) && (
        <EditableFact label="Responsible" editor={on((close: () => void) => <PositionEditor a={a} edit={edit} close={close} />)}>
          {a.position ? `${a.position.abbreviation} — ${a.position.positionName}` : '–'}
        </EditableFact>
      )}
      <Fact label="Created by">
        {a.createdBy.displayName} · {formatDate(a.dateCreated)}
      </Fact>
    </Stack>
  );
}

const stateEditable = (a: AssignmentDetail) =>
  !a.canceledByAncestor && (a.state === AssignmentState.Ongoing || a.state === AssignmentState.Canceled);

const percentEditable = (a: AssignmentDetail) => !a.hasChildren && a.state !== AssignmentState.InReview;

/** The common part of an editor that saves a value: its draft, the save in progress, its message. */
function useDraft<T>(initial: T) {
  const [draft, setDraft] = useState(initial);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  return {
    draft,
    set: (value: T) => {
      setDraft(value);
      setError(null);
    },
    saving,
    error,
    setError,
    /** Runs one save; closes on success, stays with the message on a refusal, as it was when dismissed. */
    run: async (save: () => Promise<{ ok: true } | { ok: false; message: string } | null>, close: () => void) => {
      setSaving(true);
      const result = await save();
      setSaving(false);
      if (result === null) return;
      if (result.ok) close();
      else setError(result.message);
    },
  };
}

function StateEditor({ a, edit, close }: { a: AssignmentDetail; edit: Edit; close: () => void }) {
  const d = useDraft(a.state);
  const open = a.openDescendantCount ?? 0;
  // A cancel carries the open sub-tasks along: say how many before it happens.
  const cascades = open > 0 && d.draft === AssignmentState.Canceled && a.state !== AssignmentState.Canceled;

  const save = () => {
    if (d.draft === a.state) return close();
    void d.run(
      () =>
        edit.patch(
          { state: { from: a.state, to: d.draft } },
          {
            note: true,
            confirm: cascades
              ? {
                  title: 'Cancel task',
                  text: `${open} open ${plural(open, ['sub-task is', 'sub-tasks are'])} canceled too. When you reopen the task, they reopen with it.`,
                  confirmLabel: 'Cancel task',
                }
              : undefined,
            describe: { label: 'State', mine: stateLabels[d.draft], theirs: (x) => stateLabels[x.state] },
          },
        ),
      close,
    );
  };

  return (
    <InlineEditor onSave={save} onCancel={close} saving={d.saving} error={d.error}>
      <TextField
        select
        size="small"
        fullWidth
        autoFocus
        label="State"
        value={d.draft}
        onChange={(e) => d.set(Number(e.target.value) as AssignmentState)}
      >
        {[AssignmentState.Ongoing, AssignmentState.Canceled].map((s) => (
          <MenuItem key={s} value={s}>
            {stateLabels[s]}
          </MenuItem>
        ))}
      </TextField>
    </InlineEditor>
  );
}

function DateEditor({
  a,
  parent,
  field,
  edit,
  close,
}: {
  a: AssignmentDetail;
  parent: Parent;
  field: 'dateStarted' | 'dateOfExpectedCompletion';
  edit: Edit;
  close: () => void;
}) {
  const from = dateOnly(a[field]);
  const d = useDraft(from);
  const label = field === 'dateStarted' ? 'Start date' : 'Deadline';

  const save = () => {
    if (d.draft === from) return close();
    const [start, due] = field === 'dateStarted' ? [d.draft, dateOnly(a.dateOfExpectedCompletion)] : [dateOnly(a.dateStarted), d.draft];
    const invalid = d.draft === '' && field === 'dateStarted' ? 'Fill in the start date.' : scheduleError(start, due, parent);
    if (invalid) return d.setError(invalid);
    void d.run(
      () =>
        edit.patch(
          { [field]: { from, to: d.draft } },
          { note: true, describe: { label: field === 'dateStarted' ? 'Started' : 'Deadline', mine: formatDate(d.draft), theirs: (x) => formatDate(x[field]) } },
        ),
      close,
    );
  };

  return (
    <InlineEditor onSave={save} onCancel={close} saving={d.saving} error={d.error}>
      <TextField
        type="date"
        size="small"
        fullWidth
        autoFocus
        label={label}
        value={d.draft}
        error={!!d.error}
        onChange={(e) => d.set(e.target.value)}
        slotProps={{ inputLabel: { shrink: true } }}
      />
    </InlineEditor>
  );
}

function PercentEditor({ a, edit, close }: { a: AssignmentDetail; edit: Edit; close: () => void }) {
  const d = useDraft(a.percentFinished);
  // A leaf task at 100 % that stays Ongoing is ready for review (9a): the header then offers it.
  const ready = d.draft === 100 && a.state === AssignmentState.Ongoing;

  const save = () => {
    if (d.draft === a.percentFinished) return close();
    void d.run(
      () =>
        edit.patch(
          { percentFinished: { from: a.percentFinished, to: d.draft } },
          { note: true, describe: { label: 'Progress', mine: `${d.draft} %`, theirs: (x) => `${x.percentFinished} %` } },
        ),
      close,
    );
  };

  return (
    <InlineEditor onSave={save} onCancel={close} saving={d.saving} error={d.error}>
      <Box sx={{ px: 1 }}>
        <Typography variant="caption" component="div" id="percent-label" sx={{
          color: 'text.secondary'
        }}>
          Progress: {d.draft} %
        </Typography>
        <Slider
          aria-labelledby="percent-label"
          aria-describedby={ready ? 'percent-hint' : undefined}
          value={d.draft}
          onChange={(_, value) => d.set(value as number)}
          step={5}
          min={0}
          max={100}
          valueLabelDisplay="auto"
          slotProps={{ input: { autoFocus: true } }}
        />
        {ready && (
          <Typography variant="caption" component="div" id="percent-hint" sx={{
            color: 'text.secondary'
          }}>
            {a.isReviewSubmitter ? 'Once saved, you can submit the task for review.' : 'Only the solver submits the task for review.'}
          </Typography>
        )}
      </Box>
    </InlineEditor>
  );
}

function CategoryEditor({ a, edit, close }: { a: AssignmentDetail; edit: Edit; close: () => void }) {
  const d = useDraft<number | ''>(a.category?.id ?? '');
  const categories = useQuery({
    queryKey: ['categories', a.primaryDepartmentId],
    queryFn: () => categoriesApi.forDepartment(a.primaryDepartmentId),
    staleTime: 5 * 60_000,
  });
  const name = (id: number | '') => (id === '' ? 'No category' : (categories.data?.find((c) => c.id === id)?.name ?? '–'));

  // Picked is saved: a category takes no note.
  const pick = (value: number | '') => {
    d.set(value);
    if (value === (a.category?.id ?? '')) return close();
    void d.run(
      () =>
        edit.patch(
          { categoryId: { from: a.category?.id ?? null, to: value === '' ? null : value } },
          { describe: { label: 'Category', mine: name(value), theirs: (x) => x.category?.name ?? 'No category' } },
        ),
      close,
    );
  };

  return (
    <InlineEditor onSave={() => pick(d.draft)} onCancel={close} saving={d.saving} error={d.error} hideSave>
      <TextField
        select
        size="small"
        fullWidth
        label="Category"
        value={d.draft}
        disabled={d.saving}
        onChange={(e) => pick(e.target.value === '' ? '' : Number(e.target.value))}
        slotProps={{ select: { defaultOpen: true } }}
      >
        <MenuItem value="">No category</MenuItem>
        {categories.data?.map((c) => (
          <MenuItem key={c.id} value={c.id}>
            {c.name}
          </MenuItem>
        ))}
      </TextField>
    </InlineEditor>
  );
}

function PositionEditor({ a, edit, close }: { a: AssignmentDetail; edit: Edit; close: () => void }) {
  const d = useDraft(a.position?.id ?? null);
  const functions = useQuery({
    queryKey: ['positions', a.primaryDepartmentId],
    queryFn: () => positionsApi.forDepartment(a.primaryDepartmentId),
    staleTime: 5 * 60_000,
  });
  const options = functions.data ?? [];
  const label = (f: { abbreviation: string; positionName: string }) => `${f.abbreviation} — ${f.positionName}`;

  const pick = (id: number | null) => {
    d.set(id);
    if (id === (a.position?.id ?? null)) return close();
    const mine = options.find((f) => f.id === id);
    void d.run(
      () =>
        edit.patch(
          { positionId: { from: a.position?.id ?? null, to: id } },
          {
            describe: {
              label: 'Responsible',
              mine: mine ? label(mine) : '–',
              theirs: (x) => (x.position ? label(x.position) : '–'),
            },
          },
        ),
      close,
    );
  };

  return (
    <InlineEditor onSave={() => pick(d.draft)} onCancel={close} saving={d.saving} error={d.error} hideSave>
      <Autocomplete
        size="small"
        openOnFocus
        options={options}
        value={options.find((f) => f.id === d.draft) ?? null}
        onChange={(_, f) => pick(f?.id ?? null)}
        getOptionLabel={(f) => `${label(f)}${f.manager ? ` (${f.manager.displayName})` : ''}`}
        isOptionEqualToValue={(x, y) => x.id === y.id}
        noOptionsText="The department has no positions."
        disabled={d.saving}
        renderInput={(params) => <TextField {...params} autoFocus label="Responsible" />}
      />
    </InlineEditor>
  );
}

/** A "+" (or another symbol) that opens a picker beside it: sections, Tags and the people's roles. */
export function AddButton({
  label,
  icon = <AddIcon fontSize="small" />,
  children,
}: {
  label: string;
  icon?: ReactNode;
  children: (close: () => void) => ReactNode;
}) {
  const [anchor, setAnchor] = useState<HTMLElement | null>(null);
  const close = () => setAnchor(null);
  return (
    <>
      <Tooltip title={label}>
        <IconButton size="small" aria-label={label} onClick={(e) => setAnchor(e.currentTarget)} sx={{ color: 'text.secondary', my: -0.5 }}>
          {icon}
        </IconButton>
      </Tooltip>
      <Popover
        open={anchor !== null}
        anchorEl={anchor}
        onClose={close}
        anchorOrigin={{ vertical: 'bottom', horizontal: 'right' }}
        transformOrigin={{ vertical: 'top', horizontal: 'right' }}
        slotProps={{ paper: { sx: { p: 2, width: 'min(22rem, calc(100vw - 32px))' } } }}
      >
        {children(close)}
      </Popover>
    </>
  );
}

/** A label with its "+" on the right, the values under it. */
export function ListFact({ label, add, children }: { label: string; add?: ReactNode; children: ReactNode }) {
  return (
    <Box>
      <Box sx={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 1 }}>
        <Typography variant="caption" component="dt" sx={{
          color: 'text.secondary'
        }}>
          {label}
        </Typography>
        {add}
      </Box>
      <Box component="dd" sx={{ m: 0, typography: 'body2' }}>
        {children}
      </Box>
    </Box>
  );
}

function SectionsFact({ a, edit }: { a: AssignmentDetail; edit: Edit }) {
  const toast = useToast();
  const departments = ownDepartmentFirst(a);
  const sectionQueries = useQueries({
    queries: departments.map((u) => ({ queryKey: ['sections', u.id], queryFn: () => sectionsLookupApi.forDepartment(u.id), staleTime: 5 * 60_000 })),
  });
  const taken = new Set(a.sections.map((c) => c.id));
  const options: SectionLookup[] = departments.flatMap((u, i) =>
    (sectionQueries[i]?.data ?? [])
      .filter((c) => !taken.has(c.id))
      .map((c) => ({ id: c.id, name: c.name, departmentId: u.id }))
      .sort((x, y) => byName(x.name, y.name)),
  );
  const departmentOf = (departmentId: number | undefined) => departments.find((u) => u.id === departmentId);
  const lastOne = a.sections.length <= 1;

  const add = async (section: SectionLookup) => {
    const r = await edit.call(() => assignmentsApi.addSection(a.id, section.id));
    if (!r.ok) toast.error(r.message);
  };
  const remove = async (section: AssignmentDetail['sections'][number]) => {
    const r = await edit.call(() => assignmentsApi.removeSection(a.id, section.id));
    if (!r.ok) return toast.error(r.message);
    toast(`Section ${section.name} removed.`, { action: { label: 'Undo', onClick: () => void add({ id: section.id, name: section.name }) } });
  };

  return (
    <ListFact
      label="Department: sections"
      add={
        <AddButton label="Add section">
          {(close) => (
            <Autocomplete
              size="small"
              openOnFocus
              options={options}
              groupBy={(c) => {
                const u = departmentOf(c.departmentId);
                return u ? departmentLabel(u) : '';
              }}
              getOptionLabel={(c) => c.name}
              onChange={(_, c) => {
                if (!c) return;
                close();
                void add(c);
              }}
              noOptionsText="Nothing found"
              renderInput={(params) => <TextField {...params} autoFocus label="Section" />}
            />
          )}
        </AddButton>
      }
    >
      {departmentSectionGroups(a).map((g) => (
        <Box key={g.key} sx={{ display: 'flex', flexWrap: 'wrap', alignItems: 'center', gap: 0.5, mt: 0.25 }}>
          <Box component="span">{g.label}:</Box>
          {g.sections.length === 0 && (
            <Box component="span" sx={{ color: 'text.secondary' }}>
              –
            </Box>
          )}
          {g.sections.map((c) => (
            <Chip
              key={c.id}
              size="small"
              label={c.name}
              // The last section can be replaced, not removed (one is required).
              onDelete={lastOne ? undefined : () => void remove(c)}
            />
          ))}
        </Box>
      ))}
    </ListFact>
  );
}

function TagsFact({ a, edit }: { a: AssignmentDetail; edit: Edit }) {
  const toast = useToast();
  const tags = useQuery({ queryKey: ['tags'], queryFn: tagsApi.all, staleTime: 5 * 60_000 });
  const taken = new Set(a.tags.map((t) => t.name));
  const [input, setInput] = useState('');

  const add = async (name: string) => {
    const r = await edit.call(() => assignmentsApi.addTag(a.id, name));
    if (!r.ok) toast.error(r.message);
  };
  const remove = async (tag: { id: number; name: string }) => {
    const r = await edit.call(() => assignmentsApi.removeTag(a.id, tag.id));
    if (!r.ok) return toast.error(r.message);
    toast(`Tag ${tag.name} removed.`, { action: { label: 'Undo', onClick: () => void add(tag.name) } });
  };

  return (
    <ListFact
      label="Tags"
      add={
        <AddButton label="Add tag">
          {(close) => (
            <Autocomplete<TagLookup | string, false, false, true>
              size="small"
              freeSolo
              openOnFocus
              options={(tags.data ?? []).filter((t) => !taken.has(t.name))}
              inputValue={input}
              onInputChange={(_, value) => setInput(value)}
              getOptionLabel={(t) => (typeof t === 'string' ? t : t.name)}
              onChange={(_, t) => {
                const name = (typeof t === 'string' ? t : t?.name ?? '').trim();
                if (!name) return;
                setInput('');
                close();
                void add(name);
              }}
              renderInput={(params) => (
                <TextField {...params} autoFocus label="Tag" helperText="Press Enter to add a new tag." />
              )}
            />
          )}
        </AddButton>
      }
    >
      {a.tags.length === 0 ? (
        <Box component="span" sx={{ color: 'text.secondary' }}>
          –
        </Box>
      ) : (
        <Box sx={{ display: 'flex', flexWrap: 'wrap', gap: 0.5, mt: 0.25 }}>
          {a.tags.map((tag) => (
            <Chip
              key={tag.id}
              size="small"
              label={tag.name}
              onDelete={() => void remove(tag)}
            />
          ))}
        </Box>
      )}
    </ListFact>
  );
}
