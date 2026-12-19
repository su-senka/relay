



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
  /** null: every year (Overdue tasks). */
  year: number | null;
  skip: number;
  take: number;
  name: string;
  states?: AssignmentStateFilter[] | null;
  sections?: number[] | null;
  categories?: number[] | null;
  solver?: string | null;
  coworker?: string | null;
  dateCompletedFrom?: string | null;
  dateCompletedTo?: string | null;
  description?: string | null;
  /** One term against name, number, description and attachment names. */
  search?: string | null;
  /** Search and filters reach every level; rows come flat. Off: top level only. */
  includeSubAssignments?: boolean;
  /** Prefix of the number after the department code, spaces ignored, trailing `*` optional. */
  codePrefix?: string | null;
  tagIds: number[];
  /** Tasks a member of this team solves or works on (Solver, Coworker). */
  teamId?: number | null;
  sortBy?: ListAssignmentsSortField | null;
  sortDescending?: boolean;
}

/** Counts behind the state segments: every level, disjoint states (`ongoing` excludes `overdue`). */
export interface AssignmentStateCounts {
  total: number;
  ongoing: number;
  inReview: number;
  overdue: number;
  completed: number;
  canceled: number;
}

export enum ExportFormat {
  Xlsx = 0,
  Csv = 1,
}

export interface ExportPersonalAssignmentsRequest {
  filters: ListPersonalAssignmentsRequest;
  format: ExportFormat;
  ids?: number[] | null;
}

export interface ExportAssignmentsRequest {
  filters: ListAssignmentsRequest;
  format: ExportFormat;
  includeSubAssignments: boolean;
  ids?: number[] | null;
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
  /** Set for a sub-assignment, so a search result can show where it lives. */
  parentCode?: string | null;
  parentName?: string | null;
  level: number;
  code: string;
  name: string;
  description: string;
  state: AssignmentState;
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
  isLocked: boolean;
  /** Already moved to the next year: it has a copy there. */
  isTransfered?: boolean;
  /** "Canceled with parent task". */
  canceledByAncestor?: boolean;
  /** "Related to" links, stubs included. */
  linkCount?: number;
}

export interface ListAssignmentsResponse {
  results: AssignmentListItem[];
  count: number;
}

/** A row of the tree of matches, depth first under its parent. */
export interface AssignmentTreeRow extends AssignmentListItem {
  /** 0 for a top-level assignment. */
  depth: number;
  /** False for an ancestor shown for context: muted. */
  matches: boolean;
  /** An ancestor the reader may not open: no number or name, only its place in the tree. */
  hidden: boolean;
  /** The search found it in its description only. */
  matchedInDescription: boolean;
  /** The search found it in an attachment's name only. */
  matchedInAttachment: boolean;
}

export interface ListAssignmentsTreeResponse {
  results: AssignmentTreeRow[];
  /** Top-level assignments holding a match: what `skip`/`take` count. */
  count: number;
  /** Trees on this page; the next page skips this many more. */
  rootsTaken: number;
  /** Matching assignments in every tree. */
  matchCount: number;
}



export interface CompletionTrendMonth {
  month: number;
  completed: number;
  /** Tasks created that month, year-transfer copies excluded. */
  created: number;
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
  /** The task's Responsible (`responsibleGuid`). */
  Owner = 4,
}

/** One Personal tile pick: a role (null: any role) in a state (null: any state). */
export interface PersonalPick {
  participation: AssignmentParticipation | null;
  state: AssignmentStateFilter | null;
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
  /** The Personal tiles' picks: a row matching any of them is listed. Empty lists everything. */
  picks?: PersonalPick[] | null;
  /** One term against name, number, description and attachment names. */
  search?: string | null;
  /** Off: top-level tasks only. The server defaults to on. */
  includeSubAssignments?: boolean;
  codePrefix?: string | null;
  /** Tasks a member of this team solves or works on (Solver, Coworker). */
  teamId?: number | null;
  sortBy?: ListAssignmentsSortField | null;
  sortDescending?: boolean;
  skip: number;
  take: number;
}

export interface PersonalAssignmentItem {
  id: number;
  parentId: number | null;
  parentCode?: string | null;
  parentName?: string | null;
  isLocked?: boolean;
  /** "Canceled with parent task". */
  canceledByAncestor?: boolean;
  level: number;
  code: string;
  name: string;
  state: AssignmentState;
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
  totalInReview: number;
  informedTotalCount: number;
  informedCompletedCount: number;
  informedOngoingCount: number;
  informedOverdueCount: number;
  informedCanceledCount: number;
  informedInReviewCount: number;
  coworkingTotalCount: number;
  coworkingCompletedCount: number;
  coworkingOngoingCount: number;
  coworkingOverdueCount: number;
  coworkingCanceledCount: number;
  coworkingInReviewCount: number;
  responsibleTotalCount: number;
  responsibleCompletedCount: number;
  responsibleOngoingCount: number;
  responsibleOverdueCount: number;
  responsibleCanceledCount: number;
  responsibleInReviewCount: number;
  createdTotalCount: number;
  createdCompletedCount: number;
  createdOngoingCount: number;
  createdOverdueCount: number;
  createdCanceledCount: number;
  createdInReviewCount: number;
  ownerTotalCount: number;
  ownerCompletedCount: number;
  ownerOngoingCount: number;
  ownerOverdueCount: number;
  ownerCanceledCount: number;
  ownerInReviewCount: number;
}



export interface YearInfo {
  year: number;
  totalPrimary: number;
  totalSecondary: number;
  totalUnclosed: number;
}



export interface AssignmentDetail {
  id: number;
  parentId: number | null;
  level: number;
  code: string;
  name: string;
  year: number;
  state: AssignmentState;
  dateStarted: string;
  dateOfExpectedCompletion: string;
  percentFinished: number;

  category: { id: number; name: string } | null;
  description: string;
  /** sections; `departmentId` is the department each belongs to. */
  sections: { id: number; name: string; departmentId: number }[];
  /** The Responsible (responsible person); the server keeps the legacy key. */
  owner: PersonRef | null;
  /** The position holder of a top-level assignment, with whoever holds the function now. */
  position: ManagerOwnerRef | null;
  solverList: PersonRef[];
  createdBy: PersonRef;
  coworkers: PersonRef[];
  informed: PersonRef[];
  dateClosed: string | null;
  dateCreated: string;
  departments: { id: number; code: number; name: string; abbreviation: string }[];
  /** The department the assignment belongs to; the other `departments` share it. */
  primaryDepartmentId: number;
  tags: { id: number; name: string }[];
  isLocked: boolean;
  /** Already moved to the next year: it has a copy there. */
  isTransfered?: boolean;
  lockedAtUtc: string | null;
  lockedBy: PersonRef | null;
  /** Set while it is "Canceled with parent task": the ancestor whose reopen brings it back. */
  /** All null when the reader may not open that ancestor (a lock). */
  canceledByAncestor?: { id: number | null; code: string | null; name: string | null } | null;
  /** Open sub-tasks at any depth a cancel would carry along. */
  openDescendantCount?: number;

  rowVersion: string;
  /** May the caller read the attachments (and the history entries naming them)? Seeing the assignment doesn't imply it. */
  canReadAttachments: boolean;
  /** 1 = top level; from the hierarchy, never the stored `level`. */
  depth: number;
  /** Has sub-tasks: its % is computed from them. */
  hasChildren: boolean;
  /** The caller is one who sends it for review (Solver, deputy, admin), whether or not it is ready. */
  isReviewSubmitter: boolean;
  /** The caller may send it for review now (server rule: state, %, sub-tasks, role). */
  canSubmitForReview: boolean;
  /** It is in review and the caller may approve or return it. */
  canApproveReview: boolean;
  /** The caller may create a sub-task under it (who; the state rule is canCreateSubtask's). */
  canCreateSubAssignment: boolean;
}



/** The roles a person holds on a task (the server's `Relationship`). */
export enum Relationship {
  Solver = 2,
  Coworker = 3,
  Informed = 4,
}

/**
 * One field of an inline edit: the value the editor started from and the
 * new one. The server refuses it when the field no longer holds `from`.
 */
export interface FieldChange<T> {
  from: T;
  to: T;
}

/** The fields an inline edit changes; the ones left out stay as they are. Dates are `yyyy-mm-dd`. */
export interface PatchAssignmentRequest {
  name?: FieldChange<string>;
  description?: FieldChange<string>;
  state?: FieldChange<AssignmentState>;
  dateStarted?: FieldChange<string>;
  dateOfExpectedCompletion?: FieldChange<string>;
  percentFinished?: FieldChange<number>;
  categoryId?: FieldChange<number | null>;
  /** Top level only. */
  positionId?: FieldChange<number | null>;
  /** Level 2 and below only. */
  responsibleGuid?: FieldChange<string | null>;
  note?: string | null;
}

/** Every inline edit answers with the task as it now is. */
export interface InlineEditResponse {
  rowVersion: string;
  detail: AssignmentDetail;
  /** People a Description save added as Informed by mentioning them. */
  addedInformed?: string[] | null;
}

/** Direct sub-tasks naming a person as Responsible, and how many of them the caller may change. */
export interface ChildrenOwnedByResponse {
  count: number;
  changeable: number;
}

/** `skipped`: matching sub-tasks the caller may not change. */
export interface ReassignChildrenOwnerResponse {
  changed: number;
  skipped: number;
}

/** A team's members added as individuals (phase 6); `skipped` already held another role. */
export interface AddTeamResponse extends InlineEditResponse {
  added: number;
  skipped: string[];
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
  positionId?: number | null;
  /** The Responsible (level 2+); the server defaults to the creator. */
  responsibleGuid?: string | null;
  solverGuids: string[];
  coworkersGuids: string[];
  informedGuids: string[];
  departmentIds: number[];

  tags: { id: number; name: string }[];
}

export interface CreateAssignmentResponse {
  id: number;
  /** People added as Informed because the Description mentioned them. */
  addedInformed?: string[];
}



export interface CategoryLookup {
  id: number;
  name: string;
  departmentId: number;
}

export interface SectionLookup {
  id: number;
  name: string;
  /** Its department; the form adds it (the lookup is asked per department). */
  departmentId?: number;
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
  /** How the eye shows it: by the browser, in Collabora read-only, or not at all (download only). */
  viewMode: AttachmentViewMode | null;
}

export type AttachmentViewMode = 'native' | 'collabora';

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


/**
 * `collabora`: post the token to `actionUrl`. `native` (read-only sessions on PDF / images / text
 * only): no token, the page shows the downloaded file itself.
 */
export interface AttachmentEditSession {
  kind: AttachmentViewMode;
  actionUrl: string | null;
  accessToken: string | null;
  accessTokenTtl: number | null;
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
  /** People the comment added as Informed by mentioning them. */
  addedInformed?: string[];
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
  /** Canceled, left out of the card's rate. */
  totalCanceledCount: number;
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
  /** The task's code and name; null with no task, or one since deleted. */
  assignmentCode?: string | null;
  assignmentName?: string | null;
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
  dateStarted: string;
  dateOfExpectedCompletion: string;
  solverList: { displayName: string; gUID: string }[];
  state: AssignmentState;
  canEdit: boolean;
  hasChildren: boolean;
  /** "Related to" links. */
  linkCount?: number;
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

/**
 * 0: the number is taken next year, so the task gets `code` instead; 1: the number is reserved next
 * year, and the moved task uses up the reservation.
 */
export const TransferNoticeKind = { Renumbered: 0, Reservation: 1 } as const;

export interface TransferNotice {
  originId: number;
  originCode: string;
  code: string;
  kind: number;
}

export interface TransferResult {
  executed: boolean;
  notices: TransferNotice[];
  transferred: { originId: number; newId: number; code: string }[];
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



export interface GetLockImpactResponse {
  assignmentId: number;
  isLocked: boolean;
  /** People who can see the subtree today and would not once it is locked. */
  viewersLosingVisibility: number;
  /** Everyone involved in the subtree or above it, their deputies, and the admins of the departments it is shared to. */
  viewersRetainingVisibility: number;
  /** The node plus its descendants - the reach of the lock. */
  assignmentsInSubtree: number;
}

/** What deleting the selected tasks takes along: their live sub-tasks, not counting the selection itself. */
export interface DeleteImpactResponse {
  subTaskCount: number;
}

export interface ChangeAssignmentLockResponse {
  isLocked: boolean;
  lockedAtUtc: string | null;
  lockedByGuid: string | null;
  /** How many people had pins and notification subscriptions dropped by the lock. Zero on unlock. */
  subscriptionsPurgedForUsers: number;
}

/** A task on the other end of a "Related to" link, or one the picker offers. */
export interface LinkedAssignment {
  id: number;
  code: string;
  name: string;
  state: AssignmentState;
  dateOfExpectedCompletion: string;
  year: number;
  /** The department it belongs to, e.g. "FIN". */
  departmentAbbreviation: string;
  canceledByAncestor: boolean;
}

/** One link of a task; `target` is null for a task the reader may not open. */
export interface AssignmentLink {
  id: number;
  target: LinkedAssignment | null;
}

// My work: the page in one answer, every block for the chosen year.

/** A task as a row on My work. */
export interface MyWorkTask {
  id: number;
  code: string;
  name: string;
  state: AssignmentState;
  dateOfExpectedCompletion: string;
  percentFinished: number;
  canceledByAncestor: boolean;
}

/** The first rows of a block and how many there are in all. */
export interface MyWorkBlock {
  items: MyWorkTask[];
  total: number;
}

export interface MyWorkRecent {
  task: MyWorkTask;
  atUtc: string;
}

/** One save by someone else (`kinds`, as history names them) or one comment (`comment`, plain text). */
export interface MyWorkActivity {
  task: MyWorkTask;
  actor: PersonRef;
  atUtc: string;
  kinds: string[];
  comment: string | null;
}

export interface MyWork {
  inProgress: MyWorkBlock;
  awaitingMe: MyWorkBlock;
  viewed: MyWorkRecent[];
  changedByMe: MyWorkRecent[];
  activity: MyWorkActivity[];
  pinned: MyWorkTask[];
}

/** "Teams": named sets of people, kept by a department's admins. */
export interface TeamSummary {
  id: number;
  departmentId: number;
  departmentCode: number;
  departmentAbbreviation: string;
  name: string;
  description: string | null;
  memberCount: number;
}

/** A member with their open work (Solver or Coworker, Ongoing) in the team's department and the year asked. */
export interface TeamMember {
  person: PersonRef;
  open: number;
  overdue: number;
}

export interface Team extends TeamSummary {
  canManage: boolean;
  /** By name. */
  members: TeamMember[];
}


// ---- Admin → Attachments ----

export type AttachmentStateFilter = 'active' | 'deleted' | 'all';
export type AttachmentSort = 'dateInsertedDesc' | 'dateInsertedAsc' | 'nameAsc' | 'sizeDesc';

export interface AdminAttachmentFilters {
  /** Null = every department (super-admins only). */
  departmentId: number | null;
  year: number;
  skip: number;
  take: number;
  state: AttachmentStateFilter;
  sort: AttachmentSort;
  section?: { id: number; name: string } | null;
  name?: string | null;
  assignmentCode?: string | null;
  assignmentName?: string | null;
  addedBy?: string | null;
  /** yyyy-MM-dd */
  dateAddedFrom?: string | null;
  dateAddedTo?: string | null;
}

export interface AdminAttachmentRow {
  id: number;
  assignmentId: number;
  assignmentCode: string;
  assignmentName: string;
  assignmentIsLocked: boolean;
  primaryDepartmentId: number;
  primaryDepartmentCode: number;
  isSharedIn: boolean;
  fileName: string;
  contentType: string;
  /** Null until the nightly job has measured an older file. */
  sizeBytes: number | null;
  author: PersonRef;
  dateInserted: string;
  dateModified: string | null;
  isHidden: boolean;
  canDelete: boolean;
  canRestore: boolean;
}

export interface AdminAttachmentPage {
  items: AdminAttachmentRow[];
  total: number;
}

export interface AttachmentStorageAudit {
  supported: boolean;
  databaseRowCount: number;
  storageFileCount: number;
  missingFileCount: number;
  orphanFileCount: number;
  missingFiles: string[];
  orphanFiles: string[];
}

// References in rich text.

/** What a `#` chip shows; a reference the reader may not open (or deleted) is `{ id, visible: false }`. */
export interface AssignmentRef {
  id: number;
  visible: boolean;
  code?: string;
  name?: string;
  state?: AssignmentState;
  dateOfExpectedCompletion?: string;
  canceledByAncestor?: boolean;
  solvers?: string[];
  /** Null at the top level and when the reader may not open the parent. */
  parent?: { code: string; name: string } | null;
}

export interface ResolveRefsResponse {
  assignments: AssignmentRef[];
}

/** A person the `@` menu offers for a task. */
export interface MentionCandidate {
  guid: string;
  displayName: string;
  email: string;
  /** On the task: Responsible, Solver, Coworker or Informed. Anyone else is added as Informed when mentioned. */
  isParticipant: boolean;
}

/** The Profile switch "Mention notifications"; hidden while the super-admin switch is off. */
export interface MentionPreferences {
  available: boolean;
  mentionNotices: boolean;
}
