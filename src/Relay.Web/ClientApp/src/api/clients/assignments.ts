import { ApiError, http } from '../http';
import type {
  AssignmentDetail,
  AssignmentListItem,
  CreateAssignmentRequest,
  CreateAssignmentResponse,
  EditAssignmentRequest,
  EditAssignmentResponse,
  GetCompletionTrendResponse,
  HierarchyNode,
  LateAssignmentsRequest,
  LateAssignmentsSummary,
  ListAssignmentsRequest,
  ListAssignmentsResponse,
  ListPersonalAssignmentsRequest,
  ListPersonalAssignmentsResponse,
  PersonalAssignmentsCounts,
  PinnedAssignment,
  PrimaryBaseAssignment,
  ReviewAssignmentRequest,
  ReviewAssignmentResponse,
  TransferAssignmentRequest,
  YearInfo,
} from '../contracts';

const base = '/api/v1/assignments';

export const assignmentsApi = {
  list: (request: ListAssignmentsRequest) => http.post<ListAssignmentsResponse>(`${base}/list`, request),

  personalList: (request: ListPersonalAssignmentsRequest) =>
    http.post<ListPersonalAssignmentsResponse>(`${base}/personal/list`, request),

  personalCounts: () => http.get<PersonalAssignmentsCounts>(`${base}/personal-counts`),

  completionTrend: (departmentId: number, year: number) =>
    http.get<GetCompletionTrendResponse>(`${base}/completion-trend?departmentId=${departmentId}&year=${year}`),

  create: (request: CreateAssignmentRequest) => http.post<CreateAssignmentResponse>(base, request),

  update: (request: EditAssignmentRequest) => http.put<EditAssignmentResponse>(base, request),

  
  review: (request: ReviewAssignmentRequest) =>
    http.post<ReviewAssignmentResponse>(`${base}/review`, request),

  delete: (id: number) => http.delete<void>(`${base}/${id}`),

  
  canEdit: async (assignmentId: number, departmentId: number) => {
    try {
      await http.post<void>(`${base}/can-edit`, { assId: assignmentId, departmentId });
      return true;
    } catch (error) {
      if (error instanceof ApiError && error.status === 401) return false;
      throw error;
    }
  },

  detail: (id: number) => http.get<AssignmentDetail>(`${base}/detail/${id}`),

  subordinates: (id: number) => http.get<AssignmentListItem[]>(`${base}/subordinates/${id}`),

  activeYears: (departmentId: number) => http.get<YearInfo[]>(`${base}/activeyearsinfo/${departmentId}`),

  lateAssignments: (request: LateAssignmentsRequest) =>
    http.get<LateAssignmentsSummary>(
      `${base}/late-assignments?year=${request.year}&departmentId=${request.departmentId}&sectionId=${request.sectionId}&pageNumber=${request.pageNumber}&pageSize=${request.pageSize}`,
    ),

  exportLateAssignments: (request: LateAssignmentsRequest) =>
    http.download(
      `${base}/late-assignments?year=${request.year}&departmentId=${request.departmentId}&sectionId=${request.sectionId}&pageNumber=1&pageSize=9999&export=true`,
    ),

  pinned: () => http.get<PinnedAssignment[]>(`${base}/pinned`),

  
  pin: (assignmentId: number, userId: string) =>
    http.put<void>(`${base}/pin/${assignmentId}`, { userId }),

  unpin: (assignmentId: number, userId: string) =>
    http.put<void>(`${base}/unpin/${assignmentId}`, { userId }),

  hierarchy: (id: number) => http.get<HierarchyNode>(`${base}/hierarchy/${id}`),

  hierarchyChildren: (id: number) => http.get<HierarchyNode[]>(`${base}/hierarchy-children/${id}`),

  transfer: (request: TransferAssignmentRequest) => http.post<void>(`${base}/transfer`, request),

  primaryBase: (year: number, departmentId: number) =>
    http.get<PrimaryBaseAssignment[]>(`${base}/primarybase/${year}/${departmentId}`),
};
