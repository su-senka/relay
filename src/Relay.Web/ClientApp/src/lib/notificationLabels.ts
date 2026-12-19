import AddCircleOutlineIcon from '@mui/icons-material/AddCircleOutline';
import AttachFileIcon from '@mui/icons-material/AttachFile';
import CheckCircleOutlineIcon from '@mui/icons-material/CheckCircleOutline';
import ChatBubbleOutlineIcon from '@mui/icons-material/ChatBubbleOutline';
import EditOutlinedIcon from '@mui/icons-material/EditOutlined';
import EventOutlinedIcon from '@mui/icons-material/EventOutlined';
import NotificationsIcon from '@mui/icons-material/Notifications';
import PersonAddAlt1OutlinedIcon from '@mui/icons-material/PersonAddAlt1Outlined';
import PersonRemoveAlt1OutlinedIcon from '@mui/icons-material/PersonRemoveAlt1Outlined';
import RuleIcon from '@mui/icons-material/Rule';
import type { SvgIconComponent } from '@mui/icons-material';


export interface NotificationKindMeta {
  label: string;
  Icon: SvgIconComponent;
  color: 'primary' | 'success' | 'info' | 'warning' | 'error';
}

export const notificationKinds: Record<string, NotificationKindMeta> = {
  AssignmentCreated: { label: 'Nový úkol', Icon: AddCircleOutlineIcon, color: 'success' },
  AssignmentEdited: { label: 'Změna úkolu', Icon: EditOutlinedIcon, color: 'info' },
  AssignmentCompleted: { label: 'Splnění úkolu', Icon: CheckCircleOutlineIcon, color: 'success' },
  AssignmentDue: { label: 'Blížící se termín', Icon: EventOutlinedIcon, color: 'warning' },
  AssignmentInReview: { label: 'Ke kontrole', Icon: RuleIcon, color: 'warning' },
  CommentAdded: { label: 'Nový komentář', Icon: ChatBubbleOutlineIcon, color: 'info' },
  AttachmentAdded: { label: 'Nová příloha', Icon: AttachFileIcon, color: 'info' },
  PersonAdded: { label: 'Přidání do úkolu', Icon: PersonAddAlt1OutlinedIcon, color: 'primary' },
  PersonRemoved: { label: 'Odebrání z úkolu', Icon: PersonRemoveAlt1OutlinedIcon, color: 'error' },
};


export const fallbackNotificationKind: NotificationKindMeta = {
  label: 'Oznámení',
  Icon: NotificationsIcon,
  color: 'primary',
};

export function notificationKind(type: string): NotificationKindMeta {
  return notificationKinds[type] ?? fallbackNotificationKind;
}
