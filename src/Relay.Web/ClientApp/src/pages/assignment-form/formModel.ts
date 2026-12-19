import type {
  AssignmentDetail,
  SectionLookup,
  PositionLookup,
  PersonRef,
  ReservationItem,
  TagLookup,
  DepartmentResponse,
} from '../../api/contracts';
import { dateOnly, formatDate, toDateInputValue } from '../../lib/format';

/** Everything the create form holds. */
export interface FormValues {
  name: string;
  description: string;
  year: number;
  dateStarted: string;
  dateDue: string;
  categoryId: number | '';
  sections: SectionLookup[];
  position: PositionLookup | null;
  /** "Responsible" below level 1 (level 1 has the position holder): defaults to the parent's Solver. */
  responsible: PersonRef | null;
  /** One Solver. */
  solvers: PersonRef[];
  coworkers: PersonRef[];
  informed: PersonRef[];
  tags: (TagLookup | string)[];
  // top level only
  autoNumber: boolean;
  reservation: ReservationItem | null;
  share: boolean;
  extraDepartments: DepartmentResponse[];
}

/** A department whose sections the task can be filed under. */
export type SectionDepartment = { id: number; code: number; abbreviation: string };

/** A task's departments with its own (primary) one first, for the form's `sectionDepartments`. */
export const ownDepartmentFirst = (a: { departments: SectionDepartment[]; primaryDepartmentId: number }) =>
  [...a.departments].sort((x, y) => Number(y.id === a.primaryDepartmentId) - Number(x.id === a.primaryDepartmentId));

export type FieldName = 'name' | 'dateDue' | 'sections' | 'solvers' | 'reservation';
export type FormErrors = Partial<Record<FieldName, string>>;

/** The order a reader meets the fields, so the first error found is the first one on screen. */
export const fieldOrder: FieldName[] = ['name', 'dateDue', 'solvers', 'sections', 'reservation'];

/** Dates as `yyyy-mm-dd`, which order as text. */
const clamp = (day: string, from: string, to: string) => (day < from ? from : day > to ? to : day);

/** The same day next month, clamped to that month's end: 31.1. gives 28.2.. */
export function addMonth(day: Date): string {
  const last = new Date(day.getFullYear(), day.getMonth() + 2, 0).getDate();
  return toDateInputValue(new Date(day.getFullYear(), day.getMonth() + 1, Math.min(day.getDate(), last)));
}

/**
 * Defaults of a new task. Top level: due 31.12. of its year, or empty
 * when that is already past. Sub-task: due in a month, but not after its parent; "Responsible" is the
 * parent's Solver, else `me`. A top-level task has no such person (the position holder instead).
 */
export function newValues(year: number, parent?: AssignmentDetail | null, me?: PersonRef | null): FormValues {
  const today = new Date();
  const taskYear = parent?.year ?? year;
  const yearEnd = `${taskYear}-12-31`;
  return {
    name: '',
    description: '',
    year: taskYear,
    // A sub-assignment runs inside its parent: due with it, starting today if that is in range.
    dateStarted: parent ? clamp(toDateInputValue(new Date()), dateOnly(parent.dateStarted), dateOnly(parent.dateOfExpectedCompletion)) : toDateInputValue(new Date()),
    dateDue: parent
      ? [addMonth(today), dateOnly(parent.dateOfExpectedCompletion)].sort()[0]
      : yearEnd >= toDateInputValue(today) ? yearEnd : '',
    categoryId: '',
    // A sub-assignment starts in its parent's sections.
    sections: parent ? parent.sections.map((c) => ({ id: c.id, name: c.name, departmentId: c.departmentId })) : [],
    position: null,
    responsible: parent ? (parent.solverList[0] ?? me ?? null) : null,
    solvers: [],
    coworkers: [],
    informed: [],
    tags: [],
    autoNumber: true,
    reservation: null,
    share: false,
    extraDepartments: [],
  };
}

/** The name's rule, shared with the detail page's inline editor. */
export const nameError = (name: string) => (name.trim() === '' ? 'Fill in the task name.' : undefined);

/**
 * The dates' rules, shared with the detail page's inline editors: due after the start, both inside
 * the parent's. One message, the first broken rule.
 */
export function scheduleError(
  dateStarted: string,
  dateDue: string,
  parent?: Pick<AssignmentDetail, 'dateStarted' | 'dateOfExpectedCompletion'> | null,
): string | undefined {
  if (dateDue === '') return 'Fill in the deadline.';
  if (dateDue < dateStarted) return "The deadline can't be before the start.";
  if (parent && dateDue > dateOnly(parent.dateOfExpectedCompletion))
    return `The deadline can't be after the parent task's deadline (${formatDate(parent.dateOfExpectedCompletion)}).`;
  if (parent && dateStarted < dateOnly(parent.dateStarted))
    return `The start can't be before the parent task's start (${formatDate(parent.dateStarted)}).`;
  return undefined;
}

/**
 * Every problem at once, per field, in words that say what to do. Shown only after the first
 * attempt to save, so a fresh form does not scold.
 */
export function validate(
  v: FormValues,
  ctx: { topLevelCreate: boolean; parent?: AssignmentDetail | null },
): FormErrors {
  const e: FormErrors = {};
  const name = nameError(v.name);
  if (name) e.name = name;
  if (v.solvers.length === 0) e.solvers = 'Pick a solver.';
  if (v.sections.length === 0) e.sections = 'Pick at least one section.';
  const schedule = scheduleError(v.dateStarted, v.dateDue, ctx.parent);
  if (schedule) e.dateDue = schedule;
  if (ctx.topLevelCreate && !v.autoNumber && v.reservation === null) e.reservation = 'Pick a reserved number.';

  return e;
}

/** A cheap structural fingerprint for "has anything changed". */
export function fingerprint(v: FormValues): string {
  return JSON.stringify(v, (_k, val) => (val && typeof val === 'object' && 'guid' in val ? val.guid : val));
}
