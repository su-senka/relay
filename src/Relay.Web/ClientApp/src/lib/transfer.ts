import { TransferNoticeKind, type TransferAssignmentRequest, type TransferNotice } from '../api/contracts';
import { formatAssignmentCode } from './format';

/** A task as the transfer screens list it. */
export interface TransferPick {
  id: number;
  code: string;
  name: string;
}

/** One task to move, with the direct sub-tasks that go along. */
export interface TransferItem {
  id: number;
  children: { id: number }[];
}

/** Number or name, as the admin list searches: the number with or without its spaces. */
export function matchesTransferSearch(item: TransferPick, search: string): boolean {
  const q = search.trim().toLowerCase();
  if (!q) return true;
  const qCode = q.replace(/\s/g, '');
  return item.name.toLowerCase().includes(q) || (qCode !== '' && item.code.replace(/\s/g, '').includes(qCode));
}

export function transferRequest(items: TransferItem[], authorGuid: string): TransferAssignmentRequest {
  return {
    assTransferData: items.map((item) => ({
      id: item.id,
      reservations: [],
      childrenToTransfer: item.children.map((c) => ({ id: c.id, reservations: [], childrenToTransfer: [] })),
    })),
    authorGuid,
  };
}

/** What the check found, for the confirmation: the new numbers first, one per line, then the reservations. */
/** A task number never breaks across lines. */
const unbroken = (code: string) => formatAssignmentCode(code).replace(/ /g, '\u00a0');

export function transferNoticeText(notices: TransferNotice[], nextYear: number): string {
  const renumbered = notices.filter((n) => n.kind === TransferNoticeKind.Renumbered);
  const reserved = notices.filter((n) => n.kind === TransferNoticeKind.Reservation);
  const parts: string[] = [];
  if (renumbered.length > 0)
    parts.push(
      [
        `In ${nextYear} these numbers already belong to other tasks, so the moved ones get new numbers:`,
        ...renumbered.map((n) => `${unbroken(n.originCode)} → ${unbroken(n.code)}`),
      ].join('\n'),
    );
  if (reserved.length > 0)
    parts.push(
      reserved
        .map((n) => `${unbroken(n.code)} is a reserved number in ${nextYear}: the reservation goes to the moved task.`)
        .join('\n'),
    );
  return parts.join('\n\n');
}
