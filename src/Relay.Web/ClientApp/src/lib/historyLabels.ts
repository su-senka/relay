import AddCircleOutlineIcon from '@mui/icons-material/AddCircleOutlined';
import AttachFileIcon from '@mui/icons-material/AttachFile';
import AutorenewIcon from '@mui/icons-material/Autorenew';
import CancelOutlinedIcon from '@mui/icons-material/CancelOutlined';
import CategoryOutlinedIcon from '@mui/icons-material/CategoryOutlined';
import ChatBubbleOutlineIcon from '@mui/icons-material/ChatBubbleOutlined';
import CheckCircleOutlineIcon from '@mui/icons-material/CheckCircleOutlined';
import DescriptionOutlinedIcon from '@mui/icons-material/DescriptionOutlined';
import DriveFileMoveOutlinedIcon from '@mui/icons-material/DriveFileMoveOutlined';
import EditOutlinedIcon from '@mui/icons-material/EditOutlined';
import EventOutlinedIcon from '@mui/icons-material/EventOutlined';
import GroupsOutlinedIcon from '@mui/icons-material/GroupsOutlined';
import LabelOutlinedIcon from '@mui/icons-material/LabelOutlined';
import LinkOffRoundedIcon from '@mui/icons-material/LinkOffRounded';
import LinkRoundedIcon from '@mui/icons-material/LinkRounded';
import PercentIcon from '@mui/icons-material/Percent';
import PersonAddAlt1OutlinedIcon from '@mui/icons-material/PersonAddAlt1Outlined';
import PersonRemoveAlt1OutlinedIcon from '@mui/icons-material/PersonRemoveAlt1Outlined';
import ReplayIcon from '@mui/icons-material/Replay';
import RuleIcon from '@mui/icons-material/Rule';
import SubdirectoryArrowRightIcon from '@mui/icons-material/SubdirectoryArrowRight';
import type { SvgIconComponent } from '@mui/icons-material';
import { AssignmentState } from '../api/contracts';
import { stateLabels } from './format';



export const historyFieldLabels: Record<string, string> = {
  Name: 'Name',
  Description: 'Description',
  PercentFinished: 'Progress',
  State: 'State',
  DateStarted: 'Start date',
  // "Deadline" as in the form, so it is never mistaken for the day the task was done.
  DateOfExpectedCompletion: 'Deadline',
  // Named by the state saved with it where that is known (historyFormat.ts).
  DateClosed: 'Completed / canceled on',
  Category: 'Category',
  Owner: 'Responsible',
  Ownership: 'Issued by',
  // AuditFieldKeys.Responsible is what the API emits; ResponsiblePerson is kept because older
  // audit rows may still carry it. Both record the Responsible.
  Responsible: 'Responsible',
  ResponsiblePerson: 'Responsible',
  Department: 'Department',
  Lock: 'Lock',
  // Priority is gone; older history entries still name it.
  Priority: 'Priority',
  Tags: 'Tags',
  Section: 'Section',
  Solver: 'Solver',
  Coworking: 'Coworker',
  Informed: 'Informed',
  Attachment: 'Attachment',
  SubAssignment: 'Sub-task',
  Ancestor: 'Parent task',
  // "Related to": the label is the code and name, or that it is hidden.
  Link: 'Related task',
  Code: 'Task number',
};


export const historyStateValueLabels: Record<string, string> = {
  Ongoing: stateLabels[AssignmentState.Ongoing],
  Completed: stateLabels[AssignmentState.Completed],
  Canceled: stateLabels[AssignmentState.Canceled],
  InReview: stateLabels[AssignmentState.InReview],
};

export interface HistoryKindMeta {
  label: string;
  Icon: SvgIconComponent;
  /**
   * A key into `theme.app.data`, only where the event means a state, in that state's hue:
   * completed green, canceled grey, the review step violet.
   * Every other event is a neutral icon.
   */
  tone?: 'done' | 'mutedMark' | 'review';
}


export const historyKinds: Record<string, HistoryKindMeta> = {
  Created: { label: 'Task created', Icon: AddCircleOutlineIcon },
  Renamed: { label: 'Name changed', Icon: EditOutlinedIcon },
  DescriptionChanged: { label: 'Description changed', Icon: DescriptionOutlinedIcon },
  ProgressChanged: { label: 'Progress changed', Icon: PercentIcon },
  StateChanged: { label: 'State changed', Icon: AutorenewIcon },
  Completed: { label: 'Task completed', Icon: CheckCircleOutlineIcon, tone: 'done' },
  Reopened: { label: 'Task reopened', Icon: ReplayIcon },
  Canceled: { label: 'Task canceled', Icon: CancelOutlinedIcon, tone: 'mutedMark' },
  DatesChanged: { label: 'Dates changed', Icon: EventOutlinedIcon },
  CategoryChanged: { label: 'Category changed', Icon: CategoryOutlinedIcon },
  OwnerChanged: { label: 'Position changed', Icon: GroupsOutlinedIcon },
  TagsChanged: { label: 'Tags changed', Icon: LabelOutlinedIcon },
  PersonAssigned: { label: 'Person added', Icon: PersonAddAlt1OutlinedIcon },
  PersonUnassigned: { label: 'Person removed', Icon: PersonRemoveAlt1OutlinedIcon },
  SectionAttached: { label: 'Section added', Icon: AddCircleOutlineIcon },
  SectionDetached: { label: 'Section removed', Icon: CancelOutlinedIcon },
  AttachmentAdded: { label: 'Attachment added', Icon: AttachFileIcon },
  AttachmentRemoved: { label: 'Attachment removed', Icon: AttachFileIcon },
  AttachmentRestored: { label: 'Attachment restored', Icon: AttachFileIcon },
  SubAssignmentCreated: { label: 'Sub-task created', Icon: SubdirectoryArrowRightIcon },
  SubAssignmentCompleted: { label: 'Sub-task completed', Icon: SubdirectoryArrowRightIcon, tone: 'done' },
  SubAssignmentCanceled: { label: 'Sub-task canceled', Icon: SubdirectoryArrowRightIcon, tone: 'mutedMark' },
  SubAssignmentReopened: { label: 'Sub-task reopened', Icon: SubdirectoryArrowRightIcon },
  // Kind 19: what the API called SubAssignmentCanceled was always a delete.
  SubAssignmentDeleted: { label: 'Sub-task deleted', Icon: SubdirectoryArrowRightIcon },
  CanceledByAncestor: { label: 'Canceled with parent task', Icon: CancelOutlinedIcon, tone: 'mutedMark' },
  RestoredWithAncestor: { label: 'Restored with parent task', Icon: ReplayIcon },
  // The number it had in the old year was taken: the field line says "26 013 → 27 045".
  TransferredIn: { label: 'Carried over from last year under a new number', Icon: DriveFileMoveOutlinedIcon },
  LinkAdded: { label: 'Related task added', Icon: LinkRoundedIcon },
  LinkRemoved: { label: 'Related task removed', Icon: LinkOffRoundedIcon },
  NoteAdded: { label: 'Note added', Icon: ChatBubbleOutlineIcon },
  SubmittedForReview: { label: 'Submitted for review', Icon: RuleIcon, tone: 'review' },
  ReviewRejected: { label: 'Sent back for rework', Icon: ReplayIcon, tone: 'review' },
  Edited: { label: 'Task edited', Icon: EditOutlinedIcon },
};


export const fallbackHistoryKind: HistoryKindMeta = { label: 'Change', Icon: EditOutlinedIcon };

