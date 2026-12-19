import { describe, expect, it } from 'vitest';
import { daysOverdue, deleteConfirmText, plural, selectedAssignments } from './plural';

describe('English plurals', () => {
  it.each([
    [0, 'days'],
    [1, 'day'],
    [2, 'days'],
    [21, 'days'],
  ])('%i → %s', (n, word) => {
    expect(plural(n, ['day', 'days'])).toBe(word);
  });

  it('builds the phrases the UI uses', () => {
    expect(daysOverdue(1)).toBe('1 day overdue');
    expect(daysOverdue(3)).toBe('3 days overdue');
    expect(selectedAssignments(1)).toBe('1 selected task');
    expect(selectedAssignments(7)).toBe('7 selected tasks');
  });
});

describe('delete confirmation text', () => {
  it('names the sub-tasks that go along, only when there are any', () => {
    expect(deleteConfirmText(2, 0)).toBe("Delete 2 selected tasks? This can't be undone.");
    expect(deleteConfirmText(1, 3)).toBe("Delete 1 selected task? Their sub-tasks (3) are deleted too. This can't be undone.");
  });
});
