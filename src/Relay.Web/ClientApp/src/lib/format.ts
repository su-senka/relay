import { AssignmentPriority, AssignmentState } from '../api/contracts';

const dateFormatter = new Intl.DateTimeFormat('cs-CZ', { dateStyle: 'medium' });
const dateTimeFormatter = new Intl.DateTimeFormat('cs-CZ', { dateStyle: 'medium', timeStyle: 'short' });
const relativeTimeFormatter = new Intl.RelativeTimeFormat('cs-CZ', { numeric: 'auto' });

const relativeUnits: [Intl.RelativeTimeFormatUnit, number][] = [
  ['year', 31_536_000],
  ['month', 2_592_000],
  ['day', 86_400],
  ['hour', 3_600],
  ['minute', 60],
];


export function formatRelativeTime(iso: string | null | undefined): string {
  if (!iso) return '–';
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return '–';

  const diffSeconds = Math.round((date.getTime() - Date.now()) / 1000);
  const absSeconds = Math.abs(diffSeconds);

  if (absSeconds < 45) return 'právě teď';

  for (const [department, secondsInUnit] of relativeUnits) {
    if (absSeconds >= secondsInUnit) {
      return relativeTimeFormatter.format(Math.round(diffSeconds / secondsInUnit), department);
    }
  }

  return formatDateTime(iso);
}


export const currentYear = new Date().getFullYear();


export function toDateInputValue(date: Date): string {
  const month = String(date.getMonth() + 1).padStart(2, '0');
  const day = String(date.getDate()).padStart(2, '0');
  return `${date.getFullYear()}-${month}-${day}`;
}


export function dateOnly(iso: string): string {
  return iso.slice(0, 10);
}

export function formatDate(iso: string | null | undefined): string {
  if (!iso) return '–';
  const date = new Date(iso);
  return Number.isNaN(date.getTime()) ? '–' : dateFormatter.format(date);
}

export function formatDateTime(iso: string | null | undefined): string {
  if (!iso) return '–';
  const date = new Date(iso);
  return Number.isNaN(date.getTime()) ? '–' : dateTimeFormatter.format(date);
}

export const stateLabels: Record<AssignmentState, string> = {
  [AssignmentState.Ongoing]: 'Probíhá',
  [AssignmentState.Completed]: 'Splněný',
  [AssignmentState.Canceled]: 'Zrušený',
  [AssignmentState.InReview]: 'Ke kontrole',
};

export const stateColors: Record<AssignmentState, 'info' | 'success' | 'default' | 'warning'> = {
  [AssignmentState.Ongoing]: 'info',
  [AssignmentState.Completed]: 'success',
  [AssignmentState.Canceled]: 'default',
  [AssignmentState.InReview]: 'warning',
};

export const priorityLabels: Record<AssignmentPriority, string> = {
  [AssignmentPriority.None]: 'Neurčeno',
  [AssignmentPriority.Low]: 'Nízká',
  [AssignmentPriority.Normal]: 'Normální',
  [AssignmentPriority.High]: 'Vysoká',
};

export const priorityColors: Record<AssignmentPriority, 'default' | 'success' | 'warning' | 'error'> = {
  [AssignmentPriority.None]: 'default',
  [AssignmentPriority.Low]: 'success',
  [AssignmentPriority.Normal]: 'warning',
  [AssignmentPriority.High]: 'error',
};


export function formatAssignmentCode(code: string | null | undefined): string {
  if (!code) return '–';
  const trimmed = code.trim();
  if (!/^\d{2}(\d{3})+$/.test(trimmed)) return trimmed; 
  const year = trimmed.slice(0, 2);
  const triples = trimmed.slice(2).match(/.{3}/g) ?? [];
  return [year, ...triples].join(' ');
}

export function formatPeople(people: { displayName: string }[]): string {
  return people.length === 0 ? '–' : people.map((p) => p.displayName).join(', ');
}


export function initials(name: string): string {
  return name
    .split(' ')
    .filter(Boolean)
    .map((part) => part[0])
    .slice(0, 2)
    .join('')
    .toUpperCase();
}


export function daysLate(dueIso: string): number {
  const due = new Date(dueIso);
  if (Number.isNaN(due.getTime())) return 0;
  const diff = Date.now() - due.getTime();
  return Math.max(0, Math.floor(diff / 86_400_000));
}
