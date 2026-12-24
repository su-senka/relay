// The API's types are generated from openapi/v1.json into ./generated/schema.ts (`npm run gen:api`).
// This file gives them the names the client uses, and keeps the few types only the client has.
import type * as Api from './generated/schema';

export {
  AssignmentParticipation,
  AssignmentState,
  ExportFormat,
  ListAssignmentsRequestState as AssignmentStateFilter,
  ListAssignmentsSortField,
  Relationship,
  ReviewAction,
  TransferNoticeKind,
} from './generated/schema';

export type ReviewAssignmentRequest = Api.ReviewAssignmentRequest;
export type ReviewAssignmentResponse = Api.ReviewAssignmentResponse;
export type ListAssignmentsRequest = Api.ListAssignmentsRequest;
export type AssignmentStateCounts = Api.AssignmentStateCounts;
export type ExportPersonalAssignmentsRequest = Api.ExportPersonalAssignmentsRequest;
export type ExportAssignmentsRequest = Api.ExportAssignmentsRequest;
export type PersonRef = Api.PersonDto;
export type ManagerOwnerRef = Api.AssignmentPositionDto;
export type AssignmentListItem = Api.ListAssignmentsAssignmentResponse;
export type ListAssignmentsResponse = Api.ListAssignmentsResponse;
export type AssignmentTreeRow = Api.ListAssignmentsTreeRowResponse;
export type ListAssignmentsTreeResponse = Api.ListAssignmentsTreeResponse;
export type CompletionTrendMonth = Api.CompletionTrendMonth;
export type GetCompletionTrendResponse = Api.GetCompletionTrendResponse;
export type PersonalPick = Api.PersonalPick;
export type ListPersonalAssignmentsRequest = Api.ListPersonalAssingmentsRequest;
export type PersonalAssignmentItem = Api.ListPersonalAssignmentsAssignmentsResponse;
export type ListPersonalAssignmentsResponse = Api.ListPersonalAssignmentsResponse;
export type PersonalAssignmentsCounts = Api.GetPersonalAssignmentsCountsResponse;
export type YearInfo = Api.YearInfo;
export type AssignmentDetail = Api.AssignmentDetail;
export type PatchAssignmentRequest = Api.PatchAssignmentRequest;
export type InlineEditResponse = Api.InlineEditResponse;
export type ChildrenOwnedByResponse = Api.ChildrenOwnedByResponse;
export type ReassignChildrenOwnerResponse = Api.ReassignChildrenOwnerResponse;
export type AddTeamResponse = Api.AddTeamToAssignmentResponse;
export type CommentItem = Api.CommentResponse;
export type GetCommentsResponse = Api.GetCommentsResponse;
export type CreateAssignmentRequest = Api.CreateAssignmentRequest;
export type CreateAssignmentResponse = Api.CreateAssignmentResponse;
export type CategoryLookup = Api.CategoryResponse;
/** A section to pick. The lookup is asked per department, so the form adds which one. */
export type SectionLookup = Pick<Api.SectionResponse, 'id' | 'name'> & { departmentId?: number };
export type TagLookup = Api.TagResponse;
export type PositionLookup = Api.PositionResponse;
export type AttachmentItem = Api.AttachmentResponse;
export type GetAttachmentsResponse = Api.GetAttachmentsByAssignmentResponse;
export type AddAttachmentResponse = Api.AddAttachmentResponse;
export type AttachmentEditSession = Api.GetAttachmentEditSessionResponse;
export type AddCommentRequest = Api.AddCommentRequest;
export type AddCommentResponse = Api.AddCommentResponse;
export type SectionStatisticsRequest = Api.GetSectionStatisticsRequest;
export type SectionStatistics = Api.GetSectionStatisticsSectionResponse;
export type SectionStatisticsResponse = Api.GetSectionStatisticsResponse;
export type ReservationItem = Api.ReservationResponse;
export type CreateReservationRequest = Api.CreateReservedNumberRequest;
export type DepartmentResponse = Api.DepartmentResponse;
export type GetDepartmentByCodeResponse = Api.GetDepartmentByCodeResponse;
export type PinnedAssignment = Api.PinnedAssignmentResponse;
/** The server binds the deputy as a full person; it reads only who it is, so a search result does. */
export type SetDeputyRequest = Omit<Api.SetDeputyRequest, 'newDeputy'> & { newDeputy?: PersonRef | null };
export type HistoryFieldChange = Api.HistoryFieldChangeResponse;
export type HistoryItem = Api.HistoryItemResponse;
export type HistoryEntry = Api.HistoryEntryResponse;
export type GetAssignmentHistoryResponse = Api.GetAssignmentHistoryResponse;
export type NotificationSettingsResponse = Api.GetNotificationSettingsResponse;
export type NotificationItem = Api.NotificationResponse;
export type ListNotificationsResponse = Api.ListNotificationsResponse;
export type ListNotificationHistoryResponse = Api.ListNotificationHistoryResponse;
export type HierarchyNode = Api.GetAssignmentHierarchyResponse;
export type TransferAssignmentItem = Api.AssignmentTransferItem;
export type TransferAssignmentRequest = Api.TransferAssignmentDto;
export type TransferNotice = Api.TransferNotice;
export type TransferResult = Api.TransferResult;
export type PrimaryBaseAssignment = Api.AssignmentBaseData;
export type DepartmentAdmin = Api.DepartmentPersonResponse;
export type DepartmentWithAdmins = Api.DepartmentResponse;
export type GetDepartmentByIdResponse = Api.GetDepartmentByIdResponse;
export type CreateDepartmentRequest = Api.CreateDepartmentRequest;
export type CreateDepartmentResponse = Api.CreateDepartmentResponse;
export type GetLockImpactResponse = Api.GetLockImpactResponse;
export type DeleteImpactResponse = Api.GetDeleteImpactResponse;
export type ChangeAssignmentLockResponse = Api.ChangeAssignmentLockResponse;
export type LinkedAssignment = Api.LinkedAssignmentResponse;
export type AssignmentLink = Api.AssignmentLinkResponse;
export type MyWorkTask = Api.MyWorkTaskResponse;
export type MyWorkBlock = Api.MyWorkBlockResponse;
export type MyWorkRecent = Api.MyWorkRecentResponse;
export type MyWorkActivity = Api.MyWorkActivityResponse;
export type MyWork = Api.MyWorkResponse;
export type TeamSummary = Api.TeamSummaryResponse;
export type TeamMember = Api.TeamMemberResponse;
export type Team = Api.TeamResponse;
/** The server reads only the section's id. */
export type AdminAttachmentFilters = Omit<Api.AttachmentGridFiltersBo, 'section'> & {
  section?: Pick<Api.SectionBo, 'id' | 'name'> | null;
};
export type AttachmentStateFilter = Api.components['schemas']['AttachmentStateFilter'];
export type AttachmentSort = Api.components['schemas']['AttachmentSort'];
export type AdminAttachmentRow = Api.AdminAttachmentRowDto;
export type AdminAttachmentPage = Api.AdminAttachmentPageDto;
export type AttachmentStorageAudit = Api.AttachmentStorageAuditResponse;
export type AssignmentRef = Api.AssignmentRefResponse;
export type ResolveRefsResponse = Api.ResolveRefsResponse;
export type MentionCandidate = Api.MentionCandidateResponse;
export type MentionPreferences = Api.MentionPreferencesResponse;

// Only the client has these.

/**
 * One field of an inline edit: the value the editor started from and the
 * new one. The server refuses it when the field no longer holds `from`.
 */
export interface FieldChange<T> {
  from: T;
  to: T;
}

export type AttachmentViewMode = 'native' | 'collabora';

export interface AddAttachmentMetadata {
  dateInserted: string;
  assignmentId: number;

  authorGuid: string;
  year: number;
  departmentCode: number;
  overwrite: boolean;
}

export const NotificationFlag = {
  None: 0,
  OnTaskChange: 1,
  NewAttachments: 2,
  OnComments: 4,
  All: 7,
} as const;
