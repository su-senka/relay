import AddCircleOutlineIcon from '@mui/icons-material/AddCircleOutline';
import AttachFileIcon from '@mui/icons-material/AttachFile';
import AutorenewIcon from '@mui/icons-material/Autorenew';
import CancelOutlinedIcon from '@mui/icons-material/CancelOutlined';
import CategoryOutlinedIcon from '@mui/icons-material/CategoryOutlined';
import ChatBubbleOutlineIcon from '@mui/icons-material/ChatBubbleOutline';
import CheckCircleOutlineIcon from '@mui/icons-material/CheckCircleOutline';
import DescriptionOutlinedIcon from '@mui/icons-material/DescriptionOutlined';
import EditOutlinedIcon from '@mui/icons-material/EditOutlined';
import EventOutlinedIcon from '@mui/icons-material/EventOutlined';
import GroupsOutlinedIcon from '@mui/icons-material/GroupsOutlined';
import LabelOutlinedIcon from '@mui/icons-material/LabelOutlined';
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
  Name: 'Název',
  Description: 'Znění úkolu',
  PercentFinished: 'Plnění',
  State: 'Stav',
  DateStarted: 'Datum zahájení',
  DateOfExpectedCompletion: 'Datum splnění',
  DateClosed: 'Datum uzavření',
  Category: 'Kategorie',
  Owner: 'Zadavatel',
  Ownership: 'Zadavatel',
  ResponsiblePerson: 'Odpovědná osoba',
  Priority: 'Priorita',
  Tags: 'Štítky',
  Section: 'Celek',
  Solver: 'Řešitel',
  Coworking: 'Součinnost',
  Informed: 'Informovaný',
  Attachment: 'Příloha',
  SubAssignment: 'Podúkol',
  Code: 'Číslo úkolu',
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
  color?: 'success' | 'error' | 'info' | 'warning';
}


export const historyKinds: Record<string, HistoryKindMeta> = {
  Created: { label: 'Úkol vytvořen', Icon: AddCircleOutlineIcon, color: 'success' },
  Renamed: { label: 'Změna názvu', Icon: EditOutlinedIcon },
  DescriptionChanged: { label: 'Změna znění úkolu', Icon: DescriptionOutlinedIcon },
  ProgressChanged: { label: 'Změna plnění', Icon: PercentIcon, color: 'info' },
  StateChanged: { label: 'Změna stavu', Icon: AutorenewIcon, color: 'info' },
  Completed: { label: 'Úkol splněn', Icon: CheckCircleOutlineIcon, color: 'success' },
  Reopened: { label: 'Úkol znovuotevřen', Icon: ReplayIcon, color: 'warning' },
  Canceled: { label: 'Úkol zrušen', Icon: CancelOutlinedIcon, color: 'error' },
  DatesChanged: { label: 'Změna termínů', Icon: EventOutlinedIcon },
  CategoryChanged: { label: 'Změna kategorie', Icon: CategoryOutlinedIcon },
  OwnerChanged: { label: 'Změna zadavatele', Icon: GroupsOutlinedIcon },
  TagsChanged: { label: 'Změna štítků', Icon: LabelOutlinedIcon },
  PersonAssigned: { label: 'Přidána osoba', Icon: PersonAddAlt1OutlinedIcon, color: 'success' },
  PersonUnassigned: { label: 'Odebrána osoba', Icon: PersonRemoveAlt1OutlinedIcon, color: 'error' },
  SectionAttached: { label: 'Přidán celek', Icon: AddCircleOutlineIcon },
  SectionDetached: { label: 'Odebrán celek', Icon: CancelOutlinedIcon },
  AttachmentAdded: { label: 'Přidána příloha', Icon: AttachFileIcon, color: 'success' },
  AttachmentRemoved: { label: 'Odebrána příloha', Icon: AttachFileIcon, color: 'error' },
  SubAssignmentCreated: { label: 'Vytvořen podúkol', Icon: SubdirectoryArrowRightIcon },
  SubAssignmentCanceled: { label: 'Zrušen podúkol', Icon: SubdirectoryArrowRightIcon, color: 'error' },
  NoteAdded: { label: 'Přidána poznámka', Icon: ChatBubbleOutlineIcon },
  SubmittedForReview: { label: 'Odesláno ke kontrole', Icon: RuleIcon, color: 'warning' },
  ReviewRejected: { label: 'Vráceno k přepracování', Icon: ReplayIcon, color: 'warning' },
  Edited: { label: 'Úprava úkolu', Icon: EditOutlinedIcon },
};


export const fallbackHistoryKind: HistoryKindMeta = { label: 'Změna', Icon: EditOutlinedIcon };


export function summarizeHistoryKinds(kinds: string[]): string {
  return [...new Set(kinds.map((k) => historyKinds[k]?.label ?? fallbackHistoryKind.label))].join(', ');
}
