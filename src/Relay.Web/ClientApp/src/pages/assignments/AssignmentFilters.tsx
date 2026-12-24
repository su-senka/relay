import { useRef, useState } from 'react';
import TuneRoundedIcon from '@mui/icons-material/TuneRounded';
import {
  Autocomplete,
  Box,
  Button,
  Chip,
  Popover,
  Stack,
  TextField,
} from '@mui/material';
import { SinglePersonPicker } from '../../components/SinglePersonPicker';
import { formatDate } from '../../lib/format';
import { activeFilterCount, emptyView, type ListView } from './listView';

export interface Lookup {
  id: number;
  name: string;
}

export interface FilterLookups {
  categories: Lookup[];
  sections: Lookup[];
  tags: Lookup[];
  /** The department's teams the caller sees. */
  teams: Lookup[];
}

const formatDay = (value: string) => formatDate(`${value}T00:00:00`);

function MultiLookup({
  label,
  options,
  value,
  onChange,
}: {
  label: string;
  options: Lookup[];
  value: number[];
  onChange: (ids: number[]) => void;
}) {
  return (
    <Autocomplete
      multiple
      size="small"
      options={options}
      value={options.filter((o) => value.includes(o.id))}
      onChange={(_, next) => onChange(next.map((o) => o.id))}
      getOptionLabel={(o) => o.name}
      isOptionEqualToValue={(a, b) => a.id === b.id}
      noOptionsText="Nothing found"
      renderInput={(params) => <TextField {...params} label={label} />}
    />
  );
}

/** "Team": one team; hidden while the department has none the caller sees (and none is chosen). */
function TeamField({ options, value, onChange }: { options: Lookup[]; value: number | null; onChange: (team: number | null) => void }) {
  if (options.length === 0 && value === null) return null;
  return (
    <Autocomplete
      size="small"
      options={options}
      value={options.find((o) => o.id === value) ?? null}
      onChange={(_, next) => onChange(next?.id ?? null)}
      getOptionLabel={(o) => o.name}
      isOptionEqualToValue={(a, b) => a.id === b.id}
      noOptionsText="Nothing found"
      renderInput={(params) => <TextField {...params} label="Team" helperText="Tasks its members solve or work on." />}
    />
  );
}

/** "Task number"; Enter applies the filters, as "Done" does. */
function CodePrefixField({ value, onChange, onEnter }: { value: string; onChange: (codePrefix: string) => void; onEnter: () => void }) {
  return (
    <TextField
      size="small"
      label="Task number"
      placeholder="e.g. 26 111"
      helperText="The task and its sub-tasks; without the department number."
      value={value}
      onChange={(e) => onChange(e.target.value)}
      onKeyDown={(e) => e.key === 'Enter' && onEnter()}
    />
  );
}

/** The fields of `draft` whose value differs from `view`; "Task number" without outer spaces. */
function changedFields(view: ListView, draft: Partial<ListView>): Partial<ListView> {
  const next = draft.codePrefix === undefined ? draft : { ...draft, codePrefix: draft.codePrefix.trim() };
  return Object.fromEntries(
    Object.entries(next).filter(([key, value]) => JSON.stringify(value) !== JSON.stringify(view[key as keyof ListView])),
  ) as Partial<ListView>;
}

/**
 * The less-used filters, one button away. The panel edits a draft and the list reloads once, when
 * the panel closes: "Done", Enter in "Task number", Esc or a click outside all apply it. The
 * badge on the button counts the filters in force; the tokens under the search show which.
 */
export function FiltersButton({
  view,
  lookups,
  onChange,
}: {
  view: ListView;
  lookups: FilterLookups;
  onChange: (patch: Partial<ListView>) => void;
}) {
  const anchor = useRef<HTMLButtonElement>(null);
  const [open, setOpen] = useState(false);
  const [draft, setDraft] = useState<Partial<ListView>>({});
  const count = activeFilterCount(view);
  const shown = { ...view, ...draft };
  const edit = (patch: Partial<ListView>) => setDraft((d) => ({ ...d, ...patch }));

  const close = () => {
    const changed = changedFields(view, draft);
    if (Object.keys(changed).length > 0) onChange(changed);
    setOpen(false);
  };

  return (
    <>
      <Button
        ref={anchor}
        onClick={() => {
          setDraft({});
          setOpen(true);
        }}
        startIcon={<TuneRoundedIcon />}
        aria-haspopup="dialog"
        aria-expanded={open}
        sx={{ flexShrink: 0, bgcolor: count ? 'action.selected' : 'action.hover', color: 'text.primary', px: 1.75 }}
      >
        Filters{count > 0 && <Box component="span" sx={{ ml: 0.75, fontVariantNumeric: 'tabular-nums' }}>{count}</Box>}
      </Button>

      <Popover
        open={open}
        anchorEl={anchor.current}
        onClose={close}
        anchorOrigin={{ vertical: 'bottom', horizontal: 'right' }}
        transformOrigin={{ vertical: 'top', horizontal: 'right' }}
        slotProps={{ paper: { sx: { mt: 0.75, width: 380, maxWidth: 'calc(100vw - 32px)' } } }}
      >
        <Box role="dialog" aria-label="Filters" sx={{ p: 2.5 }}>
          <Stack spacing={2}>
            <CodePrefixField value={shown.codePrefix} onChange={(codePrefix) => edit({ codePrefix })} onEnter={close} />
            <SinglePersonPicker label="Solver" value={shown.solver} onChange={(solver) => edit({ solver })} />
            <SinglePersonPicker
              label="Coworker"
              value={shown.coworker}
              onChange={(coworker) => edit({ coworker })}
            />
            <TeamField options={lookups.teams} value={shown.team} onChange={(team) => edit({ team })} />
            <MultiLookup
              label="Category"
              options={lookups.categories}
              value={shown.categories}
              onChange={(categories) => edit({ categories })}
            />
            <MultiLookup
              label="Section"
              options={lookups.sections}
              value={shown.sections}
              onChange={(sections) => edit({ sections })}
            />
            <MultiLookup label="Tags" options={lookups.tags} value={shown.tags} onChange={(tags) => edit({ tags })} />
            <Stack direction="row" spacing={1.5}>
              <TextField
                size="small"
                type="date"
                label="Due from"
                value={shown.from ?? ''}
                onChange={(e) => edit({ from: e.target.value || null })}
                slotProps={{ inputLabel: { shrink: true } }}
                fullWidth
              />
              <TextField
                size="small"
                type="date"
                label="Due to"
                value={shown.to ?? ''}
                onChange={(e) => edit({ to: e.target.value || null })}
                slotProps={{ inputLabel: { shrink: true } }}
                fullWidth
              />
            </Stack>
          </Stack>
          <Stack
            direction="row"
            sx={{
              justifyContent: 'space-between',
              mt: 2.5
            }}>
            <Button
              onClick={() =>
                edit({
                  solver: null,
                  coworker: null,
                  categories: [],
                  sections: [],
                  tags: [],
                  from: null,
                  to: null,
                  codePrefix: '',
                  team: null,
                })
              }
              disabled={activeFilterCount(shown) === 0}
            >
              Clear filters
            </Button>
            <Button variant="contained" onClick={close}>
              Done
            </Button>
          </Stack>
        </Box>
      </Popover>
    </>
  );
}

interface Token {
  key: string;
  label: string;
  remove: Partial<ListView>;
}

function tokensFor(view: ListView, lookups: FilterLookups): Token[] {
  const names = (ids: number[], from: Lookup[]) =>
    ids.map((id) => from.find((o) => o.id === id)?.name ?? `#${id}`).join(', ');
  const tokens: Token[] = [];

  if (view.codePrefix) tokens.push({ key: 'code', label: `Task number: ${view.codePrefix}`, remove: { codePrefix: '' } });
  if (view.solver) tokens.push({ key: 'solver', label: `Solver: ${view.solver.displayName}`, remove: { solver: null } });
  if (view.coworker)
    tokens.push({ key: 'coworker', label: `Coworker: ${view.coworker.displayName}`, remove: { coworker: null } });
  if (view.team !== null)
    tokens.push({ key: 'grp', label: `Team: ${names([view.team], lookups.teams)}`, remove: { team: null } });
  if (view.categories.length)
    tokens.push({ key: 'cat', label: `Category: ${names(view.categories, lookups.categories)}`, remove: { categories: [] } });
  if (view.sections.length)
    tokens.push({ key: 'ctr', label: `Section: ${names(view.sections, lookups.sections)}`, remove: { sections: [] } });
  if (view.tags.length) tokens.push({ key: 'tg', label: `Tags: ${names(view.tags, lookups.tags)}`, remove: { tags: [] } });
  if (view.from || view.to) {
    // An open end is said in words ("from 1 Jan 2026"), not as a trailing "…".
    const range =
      view.from && view.to
        ? `${formatDay(view.from)} – ${formatDay(view.to)}`
        : view.from
          ? `from ${formatDay(view.from)}`
          : `until ${formatDay(view.to!)}`;
    tokens.push({ key: 'date', label: `Deadline: ${range}`, remove: { from: null, to: null } });
  }
  return tokens;
}

/** What is filtered, each removable; "Clear all" also clears the search and the segment. */
export function FilterTokens({
  view,
  lookups,
  onChange,
}: {
  view: ListView;
  lookups: FilterLookups;
  onChange: (patch: Partial<ListView>) => void;
}) {
  const tokens = tokensFor(view, lookups);
  if (tokens.length === 0) return null;

  return (
    <Stack
      direction="row"
      spacing={1}
      useFlexGap
      aria-label="Active filters"
      sx={{
        flexWrap: 'wrap',
        alignItems: 'center'
      }}>
      {tokens.map((token) => (
        <Chip key={token.key} size="small" label={token.label} onDelete={() => onChange(token.remove)} />
      ))}
      <Button
        size="small"
        className="no-print"
        onClick={() => onChange({ ...emptyView, sortBy: view.sortBy, sortDescending: view.sortDescending, subs: view.subs })}
      >
        Clear all
      </Button>
    </Stack>
  );
}
