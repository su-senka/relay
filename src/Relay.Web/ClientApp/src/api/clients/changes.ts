import { http } from '../http';
import type { GetAssignmentHistoryResponse } from '../contracts';


export const HISTORY_MAX_TAKE = 500;

export const changesApi = {
  /** The whole history with no date or count limit, for the report. */
  all: async (assignmentId: number): Promise<GetAssignmentHistoryResponse> =>
    http.get<GetAssignmentHistoryResponse>(`/api/v1/changes?assignmentId=${assignmentId}&all=true`),

  history: async (
    assignmentId: number,
    { maxDaysOld = 365, take = 20 }: { maxDaysOld?: number; take?: number } = {},
  ): Promise<GetAssignmentHistoryResponse> =>
    http.get<GetAssignmentHistoryResponse>(
      `/api/v1/changes?assignmentId=${assignmentId}&maxDaysOld=${maxDaysOld}&take=${take}`,
    ),
};
