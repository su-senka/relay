import AddCircleOutlineIcon from '@mui/icons-material/AddCircleOutlined';
import AlternateEmailIcon from '@mui/icons-material/AlternateEmail';
import AssignmentReturnOutlinedIcon from '@mui/icons-material/AssignmentReturnOutlined';
import AttachFileIcon from '@mui/icons-material/AttachFile';
import BlockOutlinedIcon from '@mui/icons-material/BlockOutlined';
import CheckCircleOutlineIcon from '@mui/icons-material/CheckCircleOutlined';
import ChatBubbleOutlineIcon from '@mui/icons-material/ChatBubbleOutlined';
import EditOutlinedIcon from '@mui/icons-material/EditOutlined';
import EventBusyOutlinedIcon from '@mui/icons-material/EventBusyOutlined';
import EventOutlinedIcon from '@mui/icons-material/EventOutlined';
import NotificationsIcon from '@mui/icons-material/Notifications';
import PersonAddAlt1OutlinedIcon from '@mui/icons-material/PersonAddAlt1Outlined';
import PersonRemoveAlt1OutlinedIcon from '@mui/icons-material/PersonRemoveAlt1Outlined';
import ReplayOutlinedIcon from '@mui/icons-material/ReplayOutlined';
import RuleIcon from '@mui/icons-material/Rule';
import type { SvgIconComponent } from '@mui/icons-material';
import type { NotificationItem } from '../api/contracts';
import { formatAssignmentCode } from './format';


/**
 * `tone` is a key into `theme.app.data`, or 'neutral' for the secondary text colour — not a MUI
 * palette slot. Most kinds are neutral on purpose: the icon identifies the kind, and a feed that
 * paints every row a different hue is a feed where no hue signals anything. Only the kinds that
 * mean a state wear that state's hue: completion green,
 * due soon amber-orange, in review violet, overdue red.
 */
export type NotificationTone = 'neutral' | 'done' | 'approaching' | 'review' | 'danger';

export interface NotificationKindMeta {
  label: string;
  Icon: SvgIconComponent;
  tone: NotificationTone;
}

export const notificationKinds: Record<string, NotificationKindMeta> = {
  AssignmentCreated: { label: 'New task', Icon: AddCircleOutlineIcon, tone: 'neutral' },
  AssignmentEdited: { label: 'Task changed', Icon: EditOutlinedIcon, tone: 'neutral' },
  AssignmentCompleted: { label: 'Task completed', Icon: CheckCircleOutlineIcon, tone: 'done' },
  AssignmentDue: { label: 'Deadline approaching', Icon: EventOutlinedIcon, tone: 'approaching' },
  AssignmentInReview: { label: 'In review', Icon: RuleIcon, tone: 'review' },
  CommentAdded: { label: 'New comment', Icon: ChatBubbleOutlineIcon, tone: 'neutral' },
  AttachmentAdded: { label: 'New attachment', Icon: AttachFileIcon, tone: 'neutral' },
  PersonAdded: { label: 'Added to task', Icon: PersonAddAlt1OutlinedIcon, tone: 'neutral' },
  PersonRemoved: { label: 'Removed from task', Icon: PersonRemoveAlt1OutlinedIcon, tone: 'neutral' },
  Mentioned: { label: 'Mention', Icon: AlternateEmailIcon, tone: 'neutral' },
  // their own kinds instead of "Task changed".
  ReviewRejected: { label: 'Sent back for rework', Icon: AssignmentReturnOutlinedIcon, tone: 'neutral' },
  AncestorCanceled: { label: 'Parent task canceled', Icon: BlockOutlinedIcon, tone: 'neutral' },
  AncestorReopened: { label: 'Parent task reopened', Icon: ReplayOutlinedIcon, tone: 'neutral' },
  // the one reminder after the deadline, in the overdue hue.
  AssignmentOverdue: { label: 'Overdue', Icon: EventBusyOutlinedIcon, tone: 'danger' },
};


export const fallbackNotificationKind: NotificationKindMeta = {
  label: 'Notification',
  Icon: NotificationsIcon,
  tone: 'neutral',
};

export function notificationKind(type: string): NotificationKindMeta {
  return notificationKinds[type] ?? fallbackNotificationKind;
}

/** The mail subject a notification stores: "Relay task 1000 26 279 - Changed". */
const subjectPattern = /^Relay task (.+?) - (.+)$/;

/**
 * What a notification row says: what happened, to which task, and the task's number. The stored
 * message is the mail's subject, which names only the number; its tail is the most exact word for
 * what happened ("Sent back for rework", "Sub-task completed"), so it leads when it is there.
 * A message of any other shape is shown as it is.
 */
export function notificationText(item: NotificationItem): { what: string; task: string | null; code: string | null } {
  const subject = subjectPattern.exec(item.message);
  const code = item.assignmentCode ? formatAssignmentCode(item.assignmentCode) : (subject?.[1] ?? null);
  if (!subject) return { what: notificationKind(item.type).label, task: item.assignmentName ?? item.message, code };
  const tail = subject[2].trim();
  return { what: tail === 'Changed' ? notificationKind(item.type).label : tail, task: item.assignmentName ?? null, code };
}
