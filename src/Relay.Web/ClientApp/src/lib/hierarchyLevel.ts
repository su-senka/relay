import { AssignmentState, type HierarchyNode } from '../api/contracts';
import { deadlineText } from './deadline';
import { dateOnly, type StatusKey } from './format';

/** One level of the hierarchy tree: how its sub-tasks are ordered and which are shown. */
export interface LevelView {
  sort: LevelSortKey;
  descending: boolean;
  states: StatusKey[];
  q: string;
  /** yyyy-mm-dd, inclusive, on Deadline. */
  from: string | null;
  to: string | null;
}

export type LevelSortKey = 'code' | 'name' | 'started' | 'due' | 'state' | 'percent';

export const levelSortLabels: Record<LevelSortKey, string> = {
  code: 'Number',
  name: 'Name',
  started: 'Started',
  due: 'Deadline',
  state: 'State',
  percent: 'Progress',
};

export const defaultLevelView: LevelView = { sort: 'code', descending: false, states: [], q: '', from: null, to: null };

/** The disjoint state a row shows: Overdue instead of Ongoing once the deadline has passed. */
export function nodeStatus(node: HierarchyNode, now = new Date()): StatusKey {
  if (deadlineText(node.dateOfExpectedCompletion, node.state, now).overdue) return 'overdue';
  switch (node.state) {
    case AssignmentState.Completed:
      return 'completed';
    case AssignmentState.Canceled:
      return 'canceled';
    case AssignmentState.InReview:
      return 'review';
    default:
      return 'ongoing';
  }
}

/** The order of `statuses` in lib/format.ts, so sorting by State reads like the filter chips. */
const statusOrder: StatusKey[] = ['ongoing', 'review', 'overdue', 'completed', 'canceled'];

const collator = new Intl.Collator('en', { numeric: true, sensitivity: 'base' });
const normalize = (s: string) => s.normalize('NFD').replace(/\p{Diacritic}/gu, '').toLowerCase();

/** How many filters are on, for the "Filter (n)" button. Sorting is not a filter. */
export function activeFilterCount(view: LevelView): number {
  return (view.states.length > 0 ? 1 : 0) + (view.q.trim() ? 1 : 0) + (view.from || view.to ? 1 : 0);
}

function matches(node: HierarchyNode, view: LevelView, now: Date): boolean {
  if (view.states.length > 0 && !view.states.includes(nodeStatus(node, now))) return false;
  const q = normalize(view.q.trim());
  if (q && !normalize(node.name).includes(q) && !node.code.replace(/\s/g, '').includes(q.replace(/\s/g, ''))) return false;
  const due = dateOnly(node.dateOfExpectedCompletion);
  if (view.from && due < view.from) return false;
  if (view.to && due > view.to) return false;
  return true;
}

function compare(a: HierarchyNode, b: HierarchyNode, key: LevelSortKey, now: Date): number {
  switch (key) {
    case 'name':
      return collator.compare(a.name, b.name);
    case 'started':
      return a.dateStarted.localeCompare(b.dateStarted);
    case 'due':
      return a.dateOfExpectedCompletion.localeCompare(b.dateOfExpectedCompletion);
    case 'state':
      return statusOrder.indexOf(nodeStatus(a, now)) - statusOrder.indexOf(nodeStatus(b, now));
    case 'percent':
      return a.percentFinished - b.percentFinished;
    default:
      return collator.compare(a.code, b.code);
  }
}

export interface LevelRow {
  node: HierarchyNode;
  /** Shown only because the task the page was opened for lies under it (or is it). */
  outsideFilter: boolean;
}

/**
 * The level's sub-tasks sorted and filtered. A node in `keepIds` (the path to the current task)
 * stays even when the filter would drop it, so the page never loses the task it was opened for.
 * Ties fall back to Number ↑, so the order is always stable.
 */
export function applyLevelView(nodes: HierarchyNode[], view: LevelView, keepIds: Set<number>, now = new Date()): LevelRow[] {
  const direction = view.descending ? -1 : 1;
  return nodes
    .map((node) => ({ node, outsideFilter: !matches(node, view, now) }))
    .filter((row) => !row.outsideFilter || keepIds.has(row.node.id))
    .sort((a, b) => direction * compare(a.node, b.node, view.sort, now) || compare(a.node, b.node, 'code', now));
}
