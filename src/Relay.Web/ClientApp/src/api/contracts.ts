



export enum AssignmentState {
  Ongoing = 0,
  Completed = 1,
  Canceled = 2,
  
  InReview = 3,
}


export enum ReviewAction {
  Submit = 0,
  Approve = 1,
  Reject = 2,
}

export interface ReviewAssignmentRequest {
  id: number;
  action: ReviewAction;
  note?: string | null;
  rowVersion: string;
}

export interface ReviewAssignmentResponse {
  newState: AssignmentState;
}

export enum AssignmentPriority {
  None = 0,
  Low = 1,
  Normal = 2,
  High = 3,
}


export enum ListAssignmentsSortField {
  Code = 0,
  Name = 1,
  DateStarted = 2,
  DateOfExpectedCompletion = 3,
  PercentFinished = 4,
  State = 5,
}

export interface ListAssignmentsRequest {
  isGlobalSearch: boolean;
  departmentId: number;
  year: number;
  skip: number;
  take: number;
  code: string;
  name: string;
  states?: AssignmentStateFilter[] | null;
  sections?: number[] | null;
  categories?: number[] | null;
  solver?: string | null;
  coworker?: string | null;
  dateCompletedFrom?: string | null;
  dateCompletedTo?: string | null;
  description?: string | null;
  tagIds: number[];
  sortBy?: ListAssignmentsSortField | null;
  sortDescending?: boolean;
}

export interface PersonRef {
  displayName: string;
  guid: string;
  username: string;
  email: string;
}

export interface ManagerOwnerRef {
  id: number;
  abbreviation: string;
  positionName: string;
  manager: PersonRef | null;
}

export interface AssignmentListItem {
  id: number;
  parentId: number | null;
  level: number;
  code: string;
  name: string;
  description: string;
  state: AssignmentState;
  priority: AssignmentPriority;
  managerOwner: ManagerOwnerRef | null;
  solverList: PersonRef[];
  coworkers: PersonRef[];
  dateStarted: string;
  dateOfExpectedCompletion: string | null;
  sections: { id: number; name: string }[];
  percentFinished: number;
  category: { id: number; name: string } | null;
  departments: { id: number; code: number }[];
  hasChildren: boolean;
}

export interface ListAssignmentsResponse {
  results: AssignmentListItem[];
  count: number;
}



export interface CompletionTrendMonth {
  month: number;
  completed: number;
}

export interface GetCompletionTrendResponse {
  months: CompletionTrendMonth[];
}




export enum AssignmentStateFilter {
  Ongoing = 0,
  Completed = 1,
  Canceled = 2,
  InReview = 3,
  Overdue = 4,
}

export enum AssignmentParticipation {
  Informed = 0,
  Coworking = 1,
  Responsible = 2,
  Created = 3,
}

export interface ListPersonalAssignmentsRequest {
  yearFilter: number;
  codeSearchValue: string;
  nameSearchValue: string;
  descriptionSearchValue: string;
  selectedStates?: AssignmentStateFilter[] | null;
  selectedSectionIds?: number[] | null;
  selectedCategoryIds?: number[] | null;
  selectedSolverGuid?: string | null;
  selectedCoworkerGuid?: string | null;
  dateCompletedFrom?: string | null;
  dateCompletedTo?: string | null;
  selectedTags?: number[] | null;
  assignmentParticipation?: AssignmentParticipation | null;
  skip: number;
  take: number;
}

export interface PersonalAssignmentItem {
  id: number;
  parentId: number | null;
  level: number;
  code: string;
  name: string;
  state: AssignmentState;
  priority: AssignmentPriority;
  dateStarted: string;
  dateOfExpectedCompletion: string;
  percentFinished: number;
  dateClosed: string | null;
  solverList: PersonRef[];
  departments: { id: number; code: number }[];
}

export interface ListPersonalAssignmentsResponse {
  items: PersonalAssignmentItem[];
  totalCount: number;
  pageSize: number;
  pageNumber: number;
}



export interface PersonalAssignmentsCounts {
  totalCount: number;
  totalCompleted: number;
  totalOngoing: number;
  totalOverdue: number;
  totalCanceled: number;
  informedTotalCount: number;
  informedCompletedCount: number;
  informedOngoingCount: number;
  informedOverdueCount: number;
  informedCanceledCount: number;
  coworkingTotalCount: number;
  coworkingCompletedCount: number;
  coworkingOngoingCount: number;
  coworkingOverdueCount: number;
  coworkingCanceledCount: number;
  responsibleTotalCount: number;
  responsibleCompletedCount: number;
  responsibleOngoingCount: number;
  responsibleOverdueCount: number;
  responsibleCanceledCount: number;
  createdTotalCount: number;
  createdCompletedCount: number;
  createdOngoingCount: number;
  createdOverdueCount: number;
  createdCanceledCount: number;
}



export interface YearInfo {
  year: number;
  totalPrimary: number;
  totalSecondary: number;
  totalUnclosed: number;
}



export interface LateAssignmentsRequest {
  year: number;
  departmentId: number;
  
  sectionId: number;
  
  pageNumber: number;
  pageSize: number;
  
  export?: boolean;
}

export interface LateAssignmentItem {
  id: number;
  parentId: number | null;
  level: number;
  code: string;
  name: string;
  state: AssignmentState;
  priority: AssignmentPriority;
  dateStarted: string;
  dateOfExpectedCompletion: string;
  percentFinished: number;
  dateClosed: string | null;
  description: string;
  solverList: PersonRef[];
  sections: { id: number; milName: string }[];
  departments: { id: number; code: number }[];
}

export interface LateAssignmentsSummary {
  lateAssignments: LateAssignmentItem[];
  totalCount: number;
  pageNumber: number;
}



export interface ManagerOwner {
  id: number;
  abbreviation: string;
  
  fullName: string;
  person: PersonRef | null;
}

export interface AssignmentDetail {
  id: number;
  parentId: number | null;
  level: number;
  code: string;
  name: string;
  year: number;
  state: AssignmentState;
  priority: AssignmentPriority;
  dateStarted: string;
  dateOfExpectedCompletion: string;
  percentFinished: number;
  
  category: { id: number; catName: string } | null;
  description: string;
  sections: { id: number; milName: string }[];
  owner: ManagerOwner | null;
  solverList: PersonRef[];
  createdBy: PersonRef;
  coworkers: PersonRef[];
  informed: PersonRef[];
  dateClosed: string | null;
  departments: { id: number; code: number; name: string; abbreviation: string }[];
  tags: { id: number; name: string }[];
  
  rowVersion: string;
}



export interface EditPersonRef {
  guid: string;
  displayName: string;
}

export interface EditAssignmentRequest {
  id: number;
  name: string;
  state: AssignmentState;
  dateStarted: string | null;
  dateOfExpectedCompletion: string | null;
  percentFinished: number;
  category: { id: number; name: string } | null;
  managerOwner: { id: number; person: EditPersonRef; abbreviation: string } | null;
  solverList: EditPersonRef[];
  description: string;
  newCoworkers: EditPersonRef[];
  newInformed: EditPersonRef[];
  newSections: { id: number; name: string }[];
  tags: { id: number; name: string }[];
  
  note: string;
  rowVersion: string;
}

export interface EditAssignmentResponse {
  
  resultType: number;
}



export interface CommentItem {
  id: number;
  assignmentId: number;
  text: string;
  dateCreated: string;
  author: PersonRef;
}

export interface GetCommentsResponse {
  comments: CommentItem[];
}



export interface CreateAssignmentRequest {
  
  code?: string | null;
  percentFinished: number;
  dateStarted: string;
  reservedNumberGuid?: string | null;
  parentId?: number | null;
  year: number;
  level: number;
  name: string;
  dateOfExpectedCompletion: string;
  categoryId?: number | null;
  description: string;
  sectionIds: number[];
  position?: { id: number; managerGuid: string } | null;
  solverGuids: string[];
  coworkersGuids: string[];
  informedGuids: string[];
  departmentIds: number[];
  
  tags: { id: number; name: string }[];
}

export interface CreateAssignmentResponse {
  id: number;
}



export interface CategoryLookup {
  id: number;
  name: string;
  departmentId: number;
}

export interface SectionLookup {
  id: number;
  name: string;
}

export interface TagLookup {
  id: number;
  name: string;
}

export interface PositionLookup {
  id: number;
  abbreviation: string;
  positionName: string;
  manager: PersonRef | null;
}



export interface AttachmentItem {
  id: number;
  safeFileName: string;
  isHidden: boolean;
  contentType: string;
  dateInserted: string;
  
  dateModified: string | null;
  assignmentId: number;
  note: string;
  authorGuid: string;
  authorCommonName: string;
  assignmentCode: string;
}

export interface GetAttachmentsResponse {
  attachments: AttachmentItem[];
}


export interface AddAttachmentMetadata {
  dateInserted: string;
  assignmentId: number;
  
  authorGuid: string;
  year: number;
  departmentCode: number;
  overwrite: boolean;
}

export interface AddAttachmentResponse {
  id: number;
}


export interface AttachmentEditSession {
  
  actionUrl: string;
  accessToken: string;
  
  accessTokenTtl: number;
  fileName: string;
}

export interface AddCommentRequest {
  assignmentId: number;
  text: string;
  authorGuid: string;
}

export interface AddCommentResponse {
  id: number;
  created: boolean;
}



export interface SectionStatisticsRequest {
  year: number;
  departmentId: number;
  sectionIds: number[];
  returnAllSections: boolean;
}

export interface SectionStatistics {
  id: number;
  name: string;
  totalAssignments: number;
  totalCompletedCount: number;
  totalLateCount: number;
}

export interface SectionStatisticsResponse {
  sectionList: SectionStatistics[];
}



export interface ReservationItem {
  guid: string;
  number: number;
  departmentId: number;
  year: number;
  owner: PersonRef;
  note: string;
  assignmentId: number | null;
  assignmentName: string;
}


export interface CreateReservationRequest {
  reservedNumber: number;
  departmentId: number;
  assignment: number | null;
  
  owner: string;
  note: string;
  year: number;
}



export interface DepartmentResponse {
  id: number;
  code: number;
  departmentName: string;
  abbreviation: string;
}

export interface GetDepartmentByCodeResponse {
  department: DepartmentResponse;
}



export interface PinnedAssignment {
  id: number;
  name: string;
}



export interface SetDeputyRequest {
  delegatorGuid: string;
  newDeputy: PersonRef | null;
}



export interface HistoryFieldChange {
  
  field: string;
  from: string | null;
  to: string | null;
  
  fromLabel: string | null;
  
  toLabel: string | null;
}

export interface HistoryItem {
  
  kind: string;
  isSystemGenerated: boolean;
  fields: HistoryFieldChange[];
}


export interface HistoryEntry {
  correlationId: string;
  occurredAtUtc: string;
  
  actor: PersonRef;
  isSystemGenerated: boolean;
  note: string | null;
  items: HistoryItem[];
}

export interface GetAssignmentHistoryResponse {
  entries: HistoryEntry[];
  hasMore: boolean;
}




export const NotificationFlag = {
  None: 0,
  OnTaskChange: 1,
  NewAttachments: 2,
  OnComments: 4,
  All: 7,
} as const;

export interface NotificationSettingsResponse {
  assignmentId: number;
  
  settings: number;
}



export interface NotificationItem {
  id: number;
  type: string;
  message: string;
  assignmentId: number | null;
  createdAt: string;
  
  isRead: boolean;
}

export interface ListNotificationsResponse {
  items: NotificationItem[];
}


export interface ListNotificationHistoryResponse {
  items: NotificationItem[];
  hasMore: boolean;
}



export interface HierarchyNode {
  id: number;
  rootId: number;
  parentId: number | null;
  level: number;
  code: string;
  name: string;
  percentFinished: number;
  solverList: { displayName: string; gUID: string }[];
  state: AssignmentState;
  canEdit: boolean;
  hasChildren: boolean;
}



export interface TransferAssignmentItem {
  id: number;
  reservations: unknown[];
  childrenToTransfer: TransferAssignmentItem[];
}

export interface TransferAssignmentRequest {
  assTransferData: TransferAssignmentItem[];
  authorGuid: string;
}



export interface PrimaryBaseAssignment {
  id: number;
  parentId: number | null;
  level: number;
  code: string;
  name: string;
  isTransfered: boolean;
  reservations: unknown[];
  departments: { id: number; code: number }[];
}



export interface DepartmentAdmin {
  displayName: string;
  
  guid: string;
  username: string;
  email: string;
}

export interface DepartmentWithAdmins extends DepartmentResponse {
  admins: DepartmentAdmin[];
}

export interface GetDepartmentByIdResponse {
  department: DepartmentWithAdmins;
}






export interface CreateDepartmentRequest {
  code: number;
  departmentName: string;
  abbreviation: string;
}

export interface CreateDepartmentResponse {
  id: number;
}
