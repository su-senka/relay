import { AssignmentParticipation, AssignmentStateFilter, ListAssignmentsSortField } from '../../api/contracts';
import type { ListAssignmentsRequest, PersonalPick, PersonRef } from '../../api/contracts';
import { participationCards } from '../../lib/participation';

/**
 * Everything that shapes the Assignments list, as one value. It lives in the URL (so a link shares
 * the exact view) and is remembered per browser (so the page opens the way it was left).
 */
export interface ListView {
  q: string;
  /** One state, or null for all. */
  state: AssignmentStateFilter | null;
  solver: PersonRef | null;
  coworker: PersonRef | null;
  categories: number[];
  sections: number[];
  tags: number[];
  /** Deadline range, yyyy-mm-dd. */
  from: string | null;
  to: string | null;
  sortBy: ListAssignmentsSortField;
  sortDescending: boolean;
  /** Personal view: the tiles' picks, listed together (OR); none lists everything. */
  picks: PersonalPick[];
  /** Overdue tasks: the year segment; null for every year. */
  year: number | null;
  /** "Flat list": every level in one flat list. Off, a filtered list is the tree of matches. */
  subs: boolean;
  /** "Task number": prefix of the number after the department code (`26111` = 26 111 and its subtree). */
  codePrefix: string;
  /** "Team": tasks a member of the team solves or works on. */
  team: number | null;
}

/** Where a page starts when nobody has clicked a column (and, per page, where the sub-task toggle starts). */
export interface SortDefault {
  sortBy: ListAssignmentsSortField;
  sortDescending: boolean;
  subs?: boolean;
  /** Personal view: the tiles pick role and state (`sel`), so `r` and `s` are read into picks. */
  withPicks?: boolean;
}

export const defaultSort = ListAssignmentsSortField.Code;
const byNumber: SortDefault = { sortBy: defaultSort, sortDescending: false };

export const emptyView: ListView = {
  q: '',
  state: null,
  solver: null,
  coworker: null,
  categories: [],
  sections: [],
  tags: [],
  from: null,
  to: null,
  sortBy: defaultSort,
  sortDescending: false,
  picks: [],
  year: null,
  subs: false,
  codePrefix: '',
  team: null,
};

const ids = (value: string | null) => (value ? value.split(',').map(Number).filter((n) => Number.isFinite(n) && n > 0) : []);
const person = (guid: string | null, name: string | null): PersonRef | null =>
  guid ? { guid, displayName: name ?? '', username: '', email: '' } : null;

const enumValue = <E extends object>(e: E, value: string | null | undefined): E[keyof E] | null => {
  const n = value !== null && value !== undefined && value !== '' ? Number(value) : NaN;
  return Number.isInteger(n) && n in e ? (n as E[keyof E]) : null;
};

/** A pick in the URL: `role:state`, either side empty for any (`2:` is the whole Solver tile). */
const pickKey = (p: PersonalPick) => `${p.participation ?? ''}:${p.state ?? ''}`;

/**
 * Personal view's picks: `sel`, or from older links `r` (or `part`) with an optional `s`. `s`
 * alone, as the dashboard links it, picks that state in every tile.
 */
function parsePicks(params: URLSearchParams, state: AssignmentStateFilter | null): PersonalPick[] {
  const sel = params.get('sel');
  if (sel !== null) {
    const picks = new Map<string, PersonalPick>();
    for (const part of sel.split(',')) {
      const [role, pickState, rest] = part.split(':');
      if (pickState === undefined || rest !== undefined) continue;
      const pick = { participation: enumValue(AssignmentParticipation, role), state: enumValue(AssignmentStateFilter, pickState) };
      if ((role === '' || pick.participation !== null) && (pickState === '' || pick.state !== null)) picks.set(pickKey(pick), pick);
    }
    return [...picks.values()];
  }
  const role = enumValue(AssignmentParticipation, params.get('r') ?? params.get('part'));
  if (role !== null) return [{ participation: role, state }];
  return state !== null ? participationCards.map((card) => ({ participation: card.participation, state })) : [];
}

/**
 * Reads a view from the URL. Old links keep working: `n` (name) and `c` (number) become the
 * search, `part` (the old personal cards) becomes the role.
 */
export function parseView(params: URLSearchParams, sort: SortDefault = byNumber): ListView {
  const state = enumValue(AssignmentStateFilter, params.get('s')?.split(',')[0]);
  const sortParam = params.get('sb');
  const year = Number(params.get('y'));

  return {
    q: params.get('q') ?? params.get('n') ?? params.get('c') ?? '',
    state: sort.withPicks ? null : state,
    solver: person(params.get('sg'), params.get('sn')),
    coworker: person(params.get('cg'), params.get('cn')),
    categories: ids(params.get('cat')),
    sections: ids(params.get('ctr')),
    tags: ids(params.get('tg')),
    from: params.get('df'),
    to: params.get('dt'),
    sortBy: sortParam !== null && sortParam !== '' && Number(sortParam) in ListAssignmentsSortField
      ? (Number(sortParam) as ListAssignmentsSortField)
      : sort.sortBy,
    sortDescending: params.has('sd') ? params.get('sd') === '1' : sort.sortDescending,
    picks: sort.withPicks ? parsePicks(params, state) : [],
    year: Number.isInteger(year) && year > 2000 ? year : null,
    subs: params.has('sub') ? params.get('sub') === '1' : (sort.subs ?? false),
    codePrefix: params.get('cp') ?? '',
    team: ids(params.get('grp'))[0] ?? null,
  };
}

/** Writes only what differs from the empty view, so a clean list has a clean URL. */
export function toParams(view: ListView, sort: SortDefault = byNumber): URLSearchParams {
  const p = new URLSearchParams();
  if (view.q) p.set('q', view.q);
  if (view.state !== null) p.set('s', String(view.state));
  if (view.solver) {
    p.set('sg', view.solver.guid);
    p.set('sn', view.solver.displayName);
  }
  if (view.coworker) {
    p.set('cg', view.coworker.guid);
    p.set('cn', view.coworker.displayName);
  }
  if (view.categories.length) p.set('cat', view.categories.join(','));
  if (view.sections.length) p.set('ctr', view.sections.join(','));
  if (view.tags.length) p.set('tg', view.tags.join(','));
  if (view.from) p.set('df', view.from);
  if (view.to) p.set('dt', view.to);
  if (view.sortBy !== sort.sortBy) p.set('sb', String(view.sortBy));
  if (view.sortDescending !== sort.sortDescending) p.set('sd', view.sortDescending ? '1' : '0');
  if (view.picks.length) p.set('sel', view.picks.map(pickKey).join(','));
  if (view.year !== null) p.set('y', String(view.year));
  if (view.subs !== (sort.subs ?? false)) p.set('sub', view.subs ? '1' : '0');
  if (view.codePrefix) p.set('cp', view.codePrefix);
  if (view.team !== null) p.set('grp', String(view.team));
  return p;
}

/** Filters behind the Filters button (not search, not the segment or tiles): what its badge counts. */
export function activeFilterCount(view: ListView): number {
  return (
    (view.solver ? 1 : 0) +
    (view.coworker ? 1 : 0) +
    (view.categories.length ? 1 : 0) +
    (view.sections.length ? 1 : 0) +
    (view.tags.length ? 1 : 0) +
    (view.from || view.to ? 1 : 0) +
    (view.codePrefix ? 1 : 0) +
    (view.team !== null ? 1 : 0)
  );
}

export function isFiltered(view: ListView): boolean {
  return view.q !== '' || view.state !== null || view.picks.length > 0 || view.year !== null || activeFilterCount(view) > 0;
}

/** The list request for a view. The server sorts by number when told to, so the default is explicit. */
export function toRequest(
  view: ListView,
  departmentId: number,
  year: number | null,
  page: { skip: number; take: number },
  withState = true,
): ListAssignmentsRequest {
  return {
    isGlobalSearch: false,
    departmentId,
    year,
    skip: page.skip,
    take: page.take,
    name: '',
    search: view.q || null,
    includeSubAssignments: view.subs,
    codePrefix: view.codePrefix || null,
    states: withState && view.state !== null ? [view.state] : [],
    solver: view.solver?.guid ?? null,
    coworker: view.coworker?.guid ?? null,
    categories: view.categories,
    sections: view.sections,
    tagIds: view.tags,
    teamId: view.team,
    dateCompletedFrom: view.from,
    dateCompletedTo: view.to,
    sortBy: view.sortBy,
    sortDescending: view.sortDescending,
  };
}

/** Each list page remembers its own view. */
export const storageKeys = {
  assignments: 'relay.assignments.view',
  personal: 'relay.personal.view',
  late: 'relay.late.view',
} as const;

export function readStoredView(key: string = storageKeys.assignments): string {
  try {
    return window.localStorage.getItem(key) ?? '';
  } catch {
    return '';
  }
}

export function storeView(params: URLSearchParams, key: string = storageKeys.assignments) {
  try {
    const value = params.toString();
    if (value) window.localStorage.setItem(key, value);
    else window.localStorage.removeItem(key);
  } catch {
    /* private mode: the view just isn't remembered */
  }
}
