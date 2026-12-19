import { describe, expect, it } from 'vitest';
import { AssignmentState } from '../api/contracts';
import { deadlineText, deadlineNote, markTone, overdueNote } from './deadline';

const now = new Date(2026, 9, 3, 10, 0); // 3. 10. 2026, 10:00
const at = (y: number, m: number, d: number, h = 0) => new Date(y, m - 1, d, h).toISOString();

describe('deadlineText', () => {
  it.each([
    [at(2026, 10, 4), 'tomorrow', false, true],
    [at(2026, 10, 6), 'in 3 days', false, true],
    [at(2026, 10, 7), 'in 4 days', false, false],
    [at(2026, 10, 10), 'in 7 days', false, false],
    [at(2026, 10, 20), '20/10', false, false],
    [at(2027, 1, 15), '15/01/2027', false, false],
    [at(2026, 10, 2), '1 day overdue', true, false],
    [at(2026, 9, 28), '5 days overdue', true, false],
  ])('%s → %s', (iso, text, overdue, approaching) => {
    expect(deadlineText(iso, AssignmentState.Ongoing, now)).toMatchObject({ text, overdue, approaching });
  });

  it('treats a deadline of today as overdue, like the server does', () => {
    expect(deadlineText(at(2026, 10, 3), AssignmentState.Ongoing, now)).toMatchObject({ text: 'today', overdue: true, approaching: false });
  });

  // Due soon = due within 3 days, overdue wins.
  it('calls a deadline later today approaching, not overdue', () => {
    expect(deadlineText(at(2026, 10, 3, 18), AssignmentState.Ongoing, now)).toMatchObject({ text: 'today', overdue: false, approaching: true });
  });

  it('never marks closed or in-review work as approaching', () => {
    expect(deadlineText(at(2026, 10, 4), AssignmentState.InReview, now).approaching).toBe(false);
    expect(deadlineText(at(2026, 10, 4), AssignmentState.Completed, now).approaching).toBe(false);
  });

  it('shows closed work as a plain date, never overdue', () => {
    expect(deadlineText(at(2026, 9, 1), AssignmentState.Completed, now)).toMatchObject({ text: '01/09', overdue: false, approaching: false, overdueDays: null });
  });

  it('copes with no deadline', () => {
    expect(deadlineText(null, AssignmentState.Ongoing, now)).toEqual({ text: '–', date: '–', overdueDays: null, overdue: false, approaching: false });
  });
});

// An overdue row shows the date, and how late below it.
describe('overdue date and note', () => {
  const ongoing = (iso: string) => deadlineText(iso, AssignmentState.Ongoing, now);

  it('keeps the date and counts whole days past it', () => {
    expect(ongoing(at(2026, 9, 28))).toMatchObject({ date: '28/09', overdueDays: 5 });
    expect(overdueNote(ongoing(at(2026, 9, 28)))).toBe('5 days overdue');
    expect(overdueNote(ongoing(at(2026, 10, 2)))).toBe('1 day overdue');
  });

  it('says today for a deadline that fell due today', () => {
    expect(ongoing(at(2026, 10, 3))).toMatchObject({ date: '03/10', overdueDays: 0 });
    expect(overdueNote(ongoing(at(2026, 10, 3)))).toBe('today');
  });

  it('adds the year to a date from another year', () => {
    expect(ongoing(at(2025, 12, 20)).date).toBe('20/12/2025');
  });

  it('has no note when the task is not overdue', () => {
    expect(overdueNote(ongoing(at(2026, 10, 20)))).toBeNull();
    expect(overdueNote(ongoing(at(2026, 10, 3, 18)))).toBeNull();
    expect(overdueNote(deadlineText(at(2026, 9, 1), AssignmentState.Completed, now))).toBeNull();
  });
});

// Every ongoing row with a phrase shows it under the date.
describe('deadlineNote', () => {
  const ongoing = (iso: string) => deadlineText(iso, AssignmentState.Ongoing, now);

  it('gives the overdue note, or today when due today', () => {
    expect(deadlineNote(ongoing(at(2026, 9, 28)))).toBe('5 days overdue');
    expect(deadlineNote(ongoing(at(2026, 10, 3)))).toBe('today');
  });

  it('gives the phrase of a row due soon', () => {
    expect(deadlineNote(ongoing(at(2026, 10, 4)))).toBe('tomorrow');
    expect(deadlineNote(ongoing(at(2026, 10, 6)))).toBe('in 3 days');
  });

  it('has no note for a plain date or a closed task', () => {
    expect(deadlineNote(ongoing(at(2026, 10, 20)))).toBeNull();
    expect(deadlineNote(deadlineText(at(2026, 9, 1), AssignmentState.Completed, now))).toBeNull();
    expect(deadlineNote(deadlineText(null, AssignmentState.Ongoing, now))).toBeNull();
  });
});

describe('markTone', () => {
  it('picks Overdue, then due soon, then the state', () => {
    const tone = (iso: string, state = AssignmentState.Ongoing) => markTone(state, deadlineText(iso, state, now));
    expect(tone(at(2026, 10, 2))).toBe('danger');
    expect(tone(at(2026, 10, 5))).toBe('approaching');
    expect(tone(at(2026, 10, 20))).toBe('info');
    expect(tone(at(2026, 10, 5), AssignmentState.InReview)).toBe('review');
    expect(tone(at(2026, 10, 5), AssignmentState.Completed)).toBe('done');
    expect(tone(at(2026, 10, 5), AssignmentState.Canceled)).toBe('mutedMark');
  });
});
