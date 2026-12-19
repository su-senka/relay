import { describe, expect, it } from 'vitest';
import { AssignmentState } from '../api/contracts';
import { canCreateSubtask } from './assignmentActions';
import { assignmentStateLabel } from './format';

describe('cancel cascade in the client', () => {
  it('offers a sub-task only under an ongoing task', () => {
    const may = { canCreateSubAssignment: true };
    expect(canCreateSubtask({ ...may, state: AssignmentState.Ongoing })).toBe(true);
    // BUG-04, owner decision 2026-11-23: no sub-task under a task in review.
    expect(canCreateSubtask({ ...may, state: AssignmentState.InReview })).toBe(false);
    expect(canCreateSubtask({ ...may, state: AssignmentState.Completed })).toBe(false);
    expect(canCreateSubtask({ ...may, state: AssignmentState.Canceled })).toBe(false);
  });

  it('offers a sub-task only to someone the server lets create there', () => {
    // On the task, or an admin or position holder of its department.
    expect(canCreateSubtask({ state: AssignmentState.Ongoing, canCreateSubAssignment: false })).toBe(false);
  });

  it('names a task canceled with its ancestor', () => {
    expect(assignmentStateLabel({ state: AssignmentState.Canceled, canceledByAncestor: true })).toBe('Canceled with parent task');
    expect(assignmentStateLabel({ state: AssignmentState.Canceled, canceledByAncestor: null })).toBe('Canceled');
    expect(assignmentStateLabel({ state: AssignmentState.Ongoing })).toBe('Ongoing');
  });
});
