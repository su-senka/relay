import { http } from '../http';
import type {
  MentionCandidate,
  AssignmentDetail,
  AssignmentLink,
  AssignmentStateCounts,
  ExportAssignmentsRequest,
  ExportPersonalAssignmentsRequest,
  AssignmentListItem,
  ChangeAssignmentLockResponse,
  CreateAssignmentRequest,
  CreateAssignmentResponse,
  GetCompletionTrendResponse,
  DeleteImpactResponse,
  GetLockImpactResponse,
  HierarchyNode,
  AddTeamResponse,
  ChildrenOwnedByResponse,
  InlineEditResponse,
  LinkedAssignment,
  ListAssignmentsRequest,
  ListAssignmentsResponse,
  ListAssignmentsTreeResponse,
  ListPersonalAssignmentsRequest,
  ListPersonalAssignmentsResponse,
  PatchAssignmentRequest,
  PersonRef,
  PersonalAssignmentsCounts,
  PinnedAssignment,
  PrimaryBaseAssignment,
  ReassignChildrenOwnerResponse,
  Relationship,
  ReviewAssignmentRequest,
  ReviewAssignmentResponse,
  TransferAssignmentRequest,
  TransferResult,
  YearInfo,
} from '../contracts';

const base = '/api/v1/assignments';

export const assignmentsApi = {
  list: (request: ListAssignmentsRequest) => http.post<ListAssignmentsResponse>(`${base}/list`, request),

  /** The matches at every level under their ancestors; `skip`/`take` count trees. */
  listTree: (request: ListAssignmentsRequest) => http.post<ListAssignmentsTreeResponse>(`${base}/list/tree`, request),

  /** All segment counts in one request (states and paging in the request are ignored). */
  stateCounts: (request: ListAssignmentsRequest) =>
    http.post<AssignmentStateCounts>(`${base}/list/counts`, request),

  exportList: (request: ExportAssignmentsRequest) => http.downloadPost(`${base}/list/export`, request),

  personalList: (request: ListPersonalAssignmentsRequest) =>
    http.post<ListPersonalAssignmentsResponse>(`${base}/personal/list`, request),

  personalListTree: (request: ListPersonalAssignmentsRequest) =>
    http.post<ListAssignmentsTreeResponse>(`${base}/personal/list/tree`, request),

  /** Counts per role and state; without a year, across every year (the dashboard). */
  personalCounts: (year?: number) =>
    http.get<PersonalAssignmentsCounts>(`${base}/personal-counts${year !== undefined ? `?year=${year}` : ''}`),

  /** Personal view's tiles for the list's filters and search (its state, role and paging are ignored). */
  personalListCounts: (request: ListPersonalAssignmentsRequest) =>
    http.post<PersonalAssignmentsCounts>(`${base}/personal/list/counts`, request),

  exportPersonal: (request: ExportPersonalAssignmentsRequest) => http.downloadPost(`${base}/personal/export`, request),

  completionTrend: (departmentId: number, year: number) =>
    http.get<GetCompletionTrendResponse>(`${base}/completion-trend?departmentId=${departmentId}&year=${year}`),

  create: (request: CreateAssignmentRequest) => http.post<CreateAssignmentResponse>(base, request),

  // Inline editing on the detail page.
  patch: (id: number, request: PatchAssignmentRequest) => http.patch<InlineEditResponse>(`${base}/${id}`, request),

  /** Coworker or Informed. */
  addPerson: (id: number, person: PersonRef, role: Relationship.Coworker | Relationship.Informed) =>
    http.post<InlineEditResponse>(`${base}/${id}/people`, { guid: person.guid, role }),

  /** A team's members, as they are now, each as an individual. */
  addTeam: (id: number, teamId: number, role: Relationship.Coworker | Relationship.Informed) =>
    http.post<AddTeamResponse>(`${base}/${id}/teams`, { teamId, role }),

  removePerson: (id: number, guid: string, role: Relationship) =>
    http.delete<InlineEditResponse>(`${base}/${id}/people/${guid}?role=${role}`),

  /** The one Solver: whoever held it steps down. */
  setSolver: (id: number, person: PersonRef) =>
    http.put<InlineEditResponse>(`${base}/${id}/solver`, { guid: person.guid }),

  /** After a Solver change: the direct sub-tasks whose Responsible is `ownerGuid`. */
  childrenOwnedBy: (id: number, ownerGuid: string) =>
    http.get<ChildrenOwnedByResponse>(`${base}/${id}/children/owned-by/${ownerGuid}`),

  /** `toGuid` replaces `fromGuid` as Responsible of those sub-tasks; the ones the caller may not change are skipped. */
  reassignChildrenOwner: (id: number, fromGuid: string, toGuid: string) =>
    http.post<ReassignChildrenOwnerResponse>(`${base}/${id}/children/owner`, { fromGuid, toGuid }),

  addTag: (id: number, name: string) => http.post<InlineEditResponse>(`${base}/${id}/tags`, { name }),

  removeTag: (id: number, tagId: number) => http.delete<InlineEditResponse>(`${base}/${id}/tags/${tagId}`),

  addSection: (id: number, sectionId: number) => http.post<InlineEditResponse>(`${base}/${id}/sections`, { sectionId }),

  removeSection: (id: number, sectionId: number) => http.delete<InlineEditResponse>(`${base}/${id}/sections/${sectionId}`),
  // "Related to": adding and removing answer the task's links as they are now.
  links: (id: number) => http.get<AssignmentLink[]>(`${base}/${id}/links`),
  addLink: (id: number, targetId: number) => http.post<AssignmentLink[]>(`${base}/${id}/links`, { targetId }),
  removeLink: (id: number, linkId: number) => http.delete<AssignmentLink[]>(`${base}/${id}/links/${linkId}`),
  /**
   * The `#` menu: tasks the caller may open of `departmentId`,
   * the number first, never `excludeId`.
   */
  lookup: (q: string, departmentId: number, excludeId?: number, take = 8) =>
    http.get<LinkedAssignment[]>(
      `${base}/lookup?q=${encodeURIComponent(q)}&departmentId=${departmentId}${excludeId !== undefined ? `&excludeId=${excludeId}` : ''}&take=${take}`,
    ),
  /** The `@` menu: the task's people first, then the directory. */
  mentionCandidates: (id: number, q: string) =>
    http.get<MentionCandidate[]>(`${base}/${id}/mention-candidates?q=${encodeURIComponent(q)}`),
  linkCandidates: (id: number, q: string) =>
    http.get<LinkedAssignment[]>(`${base}/${id}/links/candidates?q=${encodeURIComponent(q)}`),


  review: (request: ReviewAssignmentRequest) =>
    http.post<ReviewAssignmentResponse>(`${base}/review`, request),

  delete: (id: number) => http.delete<void>(`${base}/${id}`),

  deleteImpact: (ids: number[]) => http.post<DeleteImpactResponse>(`${base}/delete-impact`, { ids }),

  /** May the caller create a top-level task (app admin, admin or position holder of their own department)? */
  canCreateTopLevel: async () => (await http.get<{ canCreateTopLevel: boolean }>(`${base}/can-create`)).canCreateTopLevel,

  canEdit: async (assignmentId: number, departmentId: number) =>
    (await http.get<{ canEdit: boolean }>(`${base}/can-edit/${assignmentId}/${departmentId}`)).canEdit,

  detail: (id: number) => http.get<AssignmentDetail>(`${base}/detail/${id}`),

  subordinates: (id: number) => http.get<AssignmentListItem[]>(`${base}/subordinates/${id}`),

  /** The children of many assignments in one request, each with its `parentId`; at most 500 ids. */
  childrenOf: (ids: number[], departmentId: number | null) =>
    http.post<AssignmentListItem[]>(`${base}/subordinates`, { ids, departmentId }),

  activeYears: (departmentId: number) => http.get<YearInfo[]>(`${base}/activeyearsinfo/${departmentId}`),

  /** The detail was opened: My work's "Viewed". */
  recordView: (id: number) => http.post<void>(`${base}/${id}/viewed`),
  pinned: () => http.get<PinnedAssignment[]>(`${base}/pinned`),


  pin: (assignmentId: number, userId: string) =>
    http.put<void>(`${base}/pin/${assignmentId}`, { userId }),

  unpin: (assignmentId: number, userId: string) =>
    http.put<void>(`${base}/unpin/${assignmentId}`, { userId }),

  hierarchy: (id: number) => http.get<HierarchyNode>(`${base}/hierarchy/${id}`),

  hierarchyChildren: (id: number) => http.get<HierarchyNode[]>(`${base}/hierarchy-children/${id}`),

  /** Without `force` the server only checks and says what it would renumber; with it, it moves. */
  transfer: (request: TransferAssignmentRequest, force: boolean) =>
    http.post<TransferResult>(`${base}/transfer${force ? '?force=true' : ''}`, request),

  primaryBase: (year: number, departmentId: number) =>
    http.get<PrimaryBaseAssignment[]>(`${base}/primarybase/${year}/${departmentId}`),


  lockImpact: (id: number) => http.get<GetLockImpactResponse>(`${base}/${id}/lock-impact`),

  lock: (id: number, rowVersion: string) =>
    http.post<ChangeAssignmentLockResponse>(`${base}/${id}/lock`, { rowVersion }),

  unlock: (id: number, rowVersion: string) =>
    http.post<ChangeAssignmentLockResponse>(`${base}/${id}/unlock`, { rowVersion }),
};
