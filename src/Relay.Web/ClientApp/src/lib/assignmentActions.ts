import { AssignmentState } from '../api/contracts';

/**
 * Whether a sub-task can be added under this assignment. One rule for Detail ("Create
 * sub-task"), the list's ⋯ menu and the quick view.
 */
export const canCreateSubtask = (a: { state: AssignmentState; canCreateSubAssignment: boolean }) =>
  // Only under an Ongoing one: a task in review, done or canceled
  // takes no new sub-task, and the server refuses it too. And only by someone the server lets create
  // there: on the task, or an admin or position holder of its department.
  a.state === AssignmentState.Ongoing && a.canCreateSubAssignment;

export const newSubtaskPath = (id: number) => `/assignments/new?parentId=${id}`;
export const hierarchyPath = (id: number) => `/assignments/${id}/hierarchy`;
