import { AssignmentState, AssignmentStateFilter } from '../api/contracts';

const dateFormatter = new Intl.DateTimeFormat('en-GB', { dateStyle: 'medium' });
const dateTimeFormatter = new Intl.DateTimeFormat('en-GB', { dateStyle: 'medium', timeStyle: 'short' });
const relativeTimeFormatter = new Intl.RelativeTimeFormat('en-GB', { numeric: 'auto' });

const relativeUnits: [Intl.RelativeTimeFormatUnit, number][] = [
  ['year', 31_536_000],
  ['month', 2_592_000],
  ['day', 86_400],
  ['hour', 3_600],
  ['minute', 60],
];


export function formatRelativeTime(iso: string | null | undefined): string {
  if (!iso) return '–';
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return '–';

  const diffSeconds = Math.round((date.getTime() - Date.now()) / 1000);
  const absSeconds = Math.abs(diffSeconds);

  if (absSeconds < 45) return 'just now';

  for (const [unit, secondsInUnit] of relativeUnits) {
    if (absSeconds >= secondsInUnit) {
      return relativeTimeFormatter.format(Math.round(diffSeconds / secondsInUnit), unit);
    }
  }

  return formatDateTime(iso);
}


export const currentYear = new Date().getFullYear();


export function toDateInputValue(date: Date): string {
  const month = String(date.getMonth() + 1).padStart(2, '0');
  const day = String(date.getDate()).padStart(2, '0');
  return `${date.getFullYear()}-${month}-${day}`;
}


export function dateOnly(iso: string): string {
  return iso.slice(0, 10);
}

export function formatDate(iso: string | null | undefined): string {
  if (!iso) return '–';
  const date = new Date(iso);
  return Number.isNaN(date.getTime()) ? '–' : dateFormatter.format(date);
}

export function formatDateTime(iso: string | null | undefined): string {
  if (!iso) return '–';
  const date = new Date(iso);
  return Number.isNaN(date.getTime()) ? '–' : dateTimeFormatter.format(date);
}

export const stateLabels: Record<AssignmentState, string> = {
  [AssignmentState.Ongoing]: 'Ongoing',
  [AssignmentState.Completed]: 'Completed',
  [AssignmentState.Canceled]: 'Canceled',
  [AssignmentState.InReview]: 'In review',
  [AssignmentState.Overdue]: 'Overdue',
};

/**
 * The state as words for one assignment: a task canceled with its ancestor reads "Canceled with
 * parent task". Same hue as Canceled.
 */
export function assignmentStateLabel(a: { state: AssignmentState; canceledByAncestor?: unknown }): string {
  return a.state === AssignmentState.Canceled && a.canceledByAncestor ? 'Canceled with parent task' : stateLabels[a.state];
}

/**
 * The date a task closed is named by how it closed, "Completed" or "Canceled", not by one word for both.
 * Only a completed or canceled task has one.
 */
export function closedFactLabel(state: AssignmentState): string {
  return state === AssignmentState.Canceled ? 'Canceled' : 'Completed';
}

/**
 * State -> a key into `theme.app.data`, not a MUI colour name. Status is drawn as a dot beside
 * the label (see AssignmentChips), so what is needed is the actual hue: Ongoing blue, Completed
 * green, In review violet, Overdue red, Canceled grey (`mutedMark`, 3:1+ like every mark).
 */
export const stateColors: Record<AssignmentState, 'info' | 'review' | 'done' | 'mutedMark' | 'danger'> = {
  [AssignmentState.Ongoing]: 'info',
  [AssignmentState.Completed]: 'done',
  [AssignmentState.Canceled]: 'mutedMark',
  [AssignmentState.InReview]: 'review',
  [AssignmentState.Overdue]: 'danger',
};

/**
 * The status table: what each state is called when counted, which filter selects it, and which
 * key of `theme.app.data` colors it. Every tile, bar and count on a screen reads from here, so one
 * state is one word and one hue everywhere. `mutedMark` is the
 * canceled grey, for dots and bars alike. Due soon is a colour only (`approaching`), not a status.
 */
export const statuses = {
  ongoing: { label: 'Ongoing', filter: AssignmentStateFilter.Ongoing, tone: 'info' },
  review: { label: 'In review', filter: AssignmentStateFilter.InReview, tone: 'review' },
  overdue: { label: 'Overdue', filter: AssignmentStateFilter.Overdue, tone: 'danger' },
  completed: { label: 'Completed', filter: AssignmentStateFilter.Completed, tone: 'done' },
  canceled: { label: 'Canceled', filter: AssignmentStateFilter.Canceled, tone: 'mutedMark' },
} as const;

export type StatusKey = keyof typeof statuses;



export function formatAssignmentCode(code: string | null | undefined): string {
  if (!code) return '–';
  const trimmed = code.trim();
  if (!/^\d{2}(\d{3})+$/.test(trimmed)) return trimmed;
  const year = trimmed.slice(0, 2);
  const triples = trimmed.slice(2).match(/.{3}/g) ?? [];
  return [year, ...triples].join(' ');
}

/**
 * The code a `#` chip shows: without the department in
 * front, up to three groups in full, a deeper one as its first two groups and its last: `1000 26 001 004 003`
 * → `26 001 … 003`. The preview shows the whole code.
 */
export function shortAssignmentCode(code: string): string {
  let groups = formatAssignmentCode(code).split(' ');
  // "1000 26 001": the department, then the two-digit year.
  if (groups.length > 2 && groups[0].length !== 2 && groups[1].length === 2) groups = groups.slice(1);
  return groups.length <= 3 ? groups.join(' ') : `${groups[0]} ${groups[1]} … ${groups[groups.length - 1]}`;
}

/**
 * A phone number as a tel: target: only digits and a leading +, so "+1 202 555 0101" dials as
 * +12025550101.
 */
export function toTel(number: string): string {
  const trimmed = number.trim();
  return (trimmed.startsWith('+') ? '+' : '') + trimmed.replace(/\D/g, '');
}

export function formatPeople(people: { displayName: string }[]): string {
  return people.length === 0 ? '–' : people.map((p) => p.displayName).join(', ');
}


export function initials(name: string): string {
  return name
    .split(' ')
    .filter(Boolean)
    .map((part) => part[0])
    .slice(0, 2)
    .join('')
    .toUpperCase();
}


/** A department in a selector: "1000 FIN", number first; the full name when it has no abbreviation. */
export function departmentOptionLabel(u: { code: number; abbreviation: string; departmentName: string }): string {
  const name = u.abbreviation || u.departmentName;
  // Some departments store their code as the name: "1350 1350" would say nothing twice.
  if (!name || name === String(u.code)) return String(u.code);
  return `${u.code} ${name}`;
}

export function daysLate(dueIso: string): number {
  const due = new Date(dueIso);
  if (Number.isNaN(due.getTime())) return 0;
  const diff = Date.now() - due.getTime();
  return Math.max(0, Math.floor(diff / 86_400_000));
}

type DepartmentSectionsSource = {
  departments: { id: number; code: number; abbreviation: string }[];
  sections: { id?: number; name: string; departmentId: number }[];
  primaryDepartmentId: number;
};

/**
 * "Department: sections" grouped by department: the assignment's own department first, then the ones it is
 * shared with, by name; sections by name. A section of a department the assignment is no longer on lands in an
 * "Other department" group (key -1), present only when it has some.
 */
export function departmentSectionGroups<C extends { name: string; departmentId: number }>(
  a: Omit<DepartmentSectionsSource, 'sections'> & { sections: C[] },
): { key: number; label: string; sections: C[] }[] {
  const byName = (x: string, y: string) => x.localeCompare(y, 'en');
  const label = (u: { code: number; abbreviation: string }) => u.abbreviation || String(u.code);
  const sectionsOf = (match: (departmentId: number) => boolean) =>
    a.sections.filter((c) => match(c.departmentId)).sort((x, y) => byName(x.name, y.name));
  const groups = [...a.departments]
    .sort((x, y) =>
      x.id === a.primaryDepartmentId ? -1 : y.id === a.primaryDepartmentId ? 1 : byName(label(x), label(y)),
    )
    .map((u) => ({ key: u.id, label: label(u), sections: sectionsOf((id) => id === u.id) }));
  const orphans = sectionsOf((id) => !a.departments.some((u) => u.id === id));
  return orphans.length ? [...groups, { key: -1, label: 'Other department', sections: orphans }] : groups;
}

/**
 * "Department: sections" as text, one line per department (export, print). A department without sections
 * says "–".
 */
export function departmentSectionLines(a: DepartmentSectionsSource): string[] {
  return departmentSectionGroups(a).map((g) => `${g.label}: ${g.sections.map((c) => c.name).join(', ') || '–'}`);
}
