import type { HistoryEntry, HistoryFieldChange, HistoryItem } from '../api/contracts';
import { formatAssignmentCode, formatDate } from './format';
import { historyFieldLabels, historyStateValueLabels } from './historyLabels';

/**
 * One changed field as words, the same in History and in the report: dates formatted, % with " %", states and people by name, a sub-task by code and name.
 * `from` or `to` is null when there is no old or no new value.
 */
export interface FieldText {
  label: string;
  from: string | null;
  to: string | null;
}

function displayValue(field: string, raw: string | null, label: string | null): string | null {
  // A sub-task is named by its code and its name, so two with the same name stay apart.
  if (field === 'SubAssignment' || field === 'Ancestor') return raw ? [formatAssignmentCode(raw), label].filter(Boolean).join(' ') : label;
  if (label) return label;
  if (raw == null || raw === '') return null;
  if (field === 'Code') return formatAssignmentCode(raw);
  if (field.startsWith('Date')) return /^\d{4}-\d{2}-\d{2}/.test(raw) ? formatDate(raw) : raw;
  if (field === 'State') return historyStateValueLabels[raw] ?? raw;
  if (field === 'PercentFinished' && /^\d+$/.test(raw)) return `${raw} %`;
  return raw;
}

/**
 * The closing date is named by what closed the task, not by one word for both: the state change saved with it says which.
 */
function closedDateLabel(fields: HistoryFieldChange[]): string {
  const state = fields.find((f) => f.field === 'State');
  const to = `${state?.to ?? ''} ${state?.toLabel ?? ''}`;
  if (/Canceled/i.test(to)) return 'Canceled on';
  if (/Completed/i.test(to)) return 'Completed on';
  return historyFieldLabels.DateClosed;
}

/** `fields` are the other changes of the same history item, for labels that depend on them. */
export function historyFieldText(f: HistoryFieldChange, fields: HistoryFieldChange[] = []): FieldText {
  return {
    label: f.field === 'DateClosed' ? closedDateLabel(fields) : (historyFieldLabels[f.field] ?? f.field),
    from: displayValue(f.field, f.from, f.fromLabel),
    to: displayValue(f.field, f.to, f.toLabel),
  };
}

/** The fields that really changed: an audit row can carry one that was saved unchanged. */
export function changedFields(item: HistoryItem): HistoryFieldChange[] {
  return item.fields.filter((f) => f.from !== f.to);
}

/**
 * The report's history: everything a person did, with the automatic % recalculation left out (it
 * follows from the sub-task changes that are listed). An entry left with nothing goes too.
 */
export function reportHistory(entries: HistoryEntry[]): HistoryEntry[] {
  return entries
    .map((e) => ({ ...e, items: e.items.filter((i) => !(i.isSystemGenerated && i.kind === 'ProgressChanged')) }))
    .filter((e) => e.items.length > 0 || e.note);
}
