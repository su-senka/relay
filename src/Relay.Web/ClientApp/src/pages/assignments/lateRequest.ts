import {
  AssignmentStateFilter,
  ListAssignmentsSortField,
  type ListAssignmentsRequest,
} from '../../api/contracts';
import { toRequest, type ListView, type SortDefault } from './listView';

/** Oldest deadline first: the longest-overdue work leads. */
export const oldestFirst: SortDefault = {
  sortBy: ListAssignmentsSortField.DateOfExpectedCompletion,
  sortDescending: false,
};

/**
 * "Overdue tasks": the main list with the "Overdue" state at every level, so its rows and
 * counts are exactly what Tasks calls overdue. The dashboard's "Needs attention" sends
 * the same request, so its number is the number on the page it links to.
 */
export function lateRequest(
  view: ListView,
  departmentId: number,
  year: number | null,
  page: { skip: number; take: number },
): ListAssignmentsRequest {
  return {
    ...toRequest({ ...view, state: null }, departmentId, year, page, false),
    isGlobalSearch: true,
    states: [AssignmentStateFilter.Overdue],
  };
}
