import { describe, expect, it } from 'vitest';
import { notificationKind } from './notificationLabels';

describe('notificationKind', () => {
  it('names the overdue reminder "Overdue" in the overdue hue', () => {
    expect(notificationKind('AssignmentOverdue')).toMatchObject({ label: 'Overdue', tone: 'danger' });
  });

  it('gives Sent back for rework and the cascade their own kinds (notification audit 2026-12, D35)', () => {
    expect(notificationKind('ReviewRejected').label).toBe('Sent back for rework');
    expect(notificationKind('AncestorCanceled').label).toBe('Parent task canceled');
    expect(notificationKind('AncestorReopened').label).toBe('Parent task reopened');
  });
});
