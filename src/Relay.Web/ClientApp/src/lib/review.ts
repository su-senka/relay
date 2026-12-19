import { ApiError } from '../api/http';
import { ReviewAction } from '../api/contracts';

/**
 * Why a review step failed, in words the person can act on. The server answers 403 (not the one
 * who may do it), 409 (someone saved in between) or 422 (the task is not, or no longer, in a state for it).
 */
export function reviewErrorMessage(error: unknown, action: ReviewAction): string {
  const submit = action === ReviewAction.Submit;
  if (error instanceof ApiError) {
    if (error.status === 403)
      return submit
        ? 'Only the solver submits the task for review.'
        : 'You can\'t approve this task or send it back for rework.';
    if (error.status === 409) return 'Someone else changed the task in the meantime. Reload the page.';
    if (error.status === 422)
      return submit
        ? 'Only an ongoing task can be submitted for review: at 100 % without sub-tasks, or with all its sub-tasks completed or canceled.'
        : 'The task is no longer waiting for review. Reload the page.';
  }
  return 'The review step failed. Please try again.';
}
