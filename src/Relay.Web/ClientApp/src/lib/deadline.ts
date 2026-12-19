import type { Theme } from '@mui/material/styles';
import { AssignmentState } from '../api/contracts';
import { stateColors } from './format';
import { daysOverdue, plural } from './plural';

const DAY = 86_400_000;
const shortDate = new Intl.DateTimeFormat('en-GB', { day: 'numeric', month: 'numeric' });
const fullDate = new Intl.DateTimeFormat('en-GB', { day: 'numeric', month: 'numeric', year: 'numeric' });

export interface DeadlineText {
  text: string;
  /** The deadline as a date ("12/11", or with the year when it is not this year's); "–" if none. */
  date: string;
  /** Whole calendar days past the deadline while overdue (0 = due today), otherwise null. */
  overdueDays: number | null;
  /** Ongoing and past the deadline: the same rule as the "Overdue" filter on the server. */
  overdue: boolean;
  /**
   * Due soon: ongoing, not yet overdue, due within {@link APPROACHING_DAYS} calendar days.
   * A colour only: no count, filter or segment.
   */
  approaching: boolean;
}

/** "Due soon" starts this many calendar days before the deadline. */
export const APPROACHING_DAYS = 3;

function startOfDay(date: Date) {
  return new Date(date.getFullYear(), date.getMonth(), date.getDate());
}

/**
 * The deadline in words for a list row: "today", "tomorrow", "in 3 days", "5 days overdue", or the
 * date when it is more than a week away. Finished and canceled work shows the plain date, since
 * "in 3 days" means nothing for something already closed.
 *
 * Overdue follows the server (`deadline <= now`), so a row marked overdue is exactly a row the
 * "Overdue" segment lists. A deadline of today is therefore already overdue.
 */
export function deadlineText(iso: string | null | undefined, state: AssignmentState, now = new Date()): DeadlineText {
  const none = { text: '–', date: '–', overdueDays: null, overdue: false, approaching: false };
  if (!iso) return none;
  const deadline = new Date(iso);
  if (Number.isNaN(deadline.getTime())) return none;

  const sameYear = deadline.getFullYear() === now.getFullYear();
  const plain = (sameYear ? shortDate : fullDate).format(deadline);

  if (state !== AssignmentState.Ongoing) return { text: plain, date: plain, overdueDays: null, overdue: false, approaching: false };

  const overdue = deadline.getTime() <= now.getTime();
  const days = Math.round((startOfDay(deadline).getTime() - startOfDay(now).getTime()) / DAY);
  // Overdue wins: a deadline earlier today is overdue, not approaching.
  const approaching = !overdue && days <= APPROACHING_DAYS;
  const base = { date: plain, overdueDays: overdue ? Math.max(0, -days) : null, overdue, approaching };

  if (days < 0) return { ...base, text: daysOverdue(-days) };
  if (days === 0) return { ...base, text: 'today' };
  if (days === 1) return { ...base, text: 'tomorrow' };
  if (days <= 7) return { ...base, text: `in ${days} ${plural(days, ['day', 'days'])}` };
  return { ...base, text: plain };
}

/**
 * The second line of an overdue deadline in a task table, under the date: "today" when it fell due
 * today, else "N days overdue". Null when not overdue.
 */
export function overdueNote(deadline: DeadlineText): string | null {
  if (deadline.overdueDays === null) return null;
  return deadline.overdueDays === 0 ? 'today' : daysOverdue(deadline.overdueDays);
}

/**
 * The second line of a deadline in a task table, under the date: the overdue note, or the phrase
 * ("today", "tomorrow", "in N days") of an ongoing row due soon. Null for a plain date.
 */
export function deadlineNote(deadline: DeadlineText): string | null {
  return overdueNote(deadline) ?? (deadline.text !== deadline.date ? deadline.text : null);
}

/** The hue a status dot takes: overdue, then due soon, then the state's own. */
export type MarkTone = 'danger' | 'approaching' | (typeof stateColors)[AssignmentState];

export function markTone(state: AssignmentState, deadline: DeadlineText): MarkTone {
  if (deadline.overdue) return 'danger';
  if (deadline.approaching) return 'approaching';
  return stateColors[state];
}

/** Deadline text: red when overdue, amber-orange when approaching, `fallback` otherwise. */
export function deadlineColor(deadline: DeadlineText, theme: Theme, fallback: string): string {
  if (deadline.overdue) return theme.app.data.danger;
  if (deadline.approaching) return theme.app.data.approaching;
  return fallback;
}
