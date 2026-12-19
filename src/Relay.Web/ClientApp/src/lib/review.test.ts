import { describe, expect, it } from 'vitest';
import { ApiError } from '../api/http';
import { ReviewAction } from '../api/contracts';
import { reviewErrorMessage } from './review';

describe('reviewErrorMessage', () => {
  it('tells a non-solver who sends a task for review', () => {
    expect(reviewErrorMessage(new ApiError(403, 'x'), ReviewAction.Submit)).toBe(
      'Only the solver submits the task for review.',
    );
  });

  it('tells a stale page apart from a wrong state and from anything else', () => {
    expect(reviewErrorMessage(new ApiError(409, 'x'), ReviewAction.Approve)).toMatch(/Someone else changed/);
    expect(reviewErrorMessage(new ApiError(422, 'x'), ReviewAction.Submit)).toMatch(/at 100 %/);
    expect(reviewErrorMessage(new ApiError(422, 'x'), ReviewAction.Reject)).toMatch(/no longer waiting for review/);
    expect(reviewErrorMessage(new Error('offline'), ReviewAction.Submit)).toMatch(/failed/);
  });
});
