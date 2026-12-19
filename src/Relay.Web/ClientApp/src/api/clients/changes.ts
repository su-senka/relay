import { http } from '../http';
import type { GetAssignmentHistoryResponse } from '../contracts';


export const HISTORY_MAX_TAKE = 500;

export const changesApi = {
  history: async (
    assignmentId: number,
    { maxDaysOld = 365, take = 20 }: { maxDaysOld?: number; take?: number } = {},
  ): Promise<GetAssignmentHistoryResponse> =>
    http.get<GetAssignmentHistoryResponse>(
      `/api/v1/changes?assignmentId=${assignmentId}&maxDaysOld=${maxDaysOld}&take=${take}`,
    ),
};
