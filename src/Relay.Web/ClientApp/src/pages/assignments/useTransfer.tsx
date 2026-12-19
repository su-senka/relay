import { useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { assignmentsApi } from '../../api/clients/assignments';
import type { TransferAssignmentRequest, TransferResult } from '../../api/contracts';
import { useUser } from '../../auth/useUser';
import { ConfirmDialog } from '../../components/ConfirmDialog';
import { transferNoticeText, transferRequest, type TransferItem } from '../../lib/transfer';
import { errorText } from '../admin/common';

interface Pending {
  request: TransferAssignmentRequest;
  title: string;
  text: string;
  confirmLabel: string;
}

/**
 * The move into the next year, as Admin → Year transfer and the detail page run it: `check` asks the
 * server what it would do and opens the confirmation with that (the numbers it renumbers, the
 * reservations it uses up); confirming moves. Render `dialog` once.
 */
export function useTransfer({
  onDone,
  onError,
}: {
  onDone: (result: TransferResult) => void;
  onError: (message: string) => void;
}) {
  const { data: user } = useUser();
  const queryClient = useQueryClient();
  // Kept after closing, so the dialog does not go blank while it fades out.
  const [pending, setPending] = useState<Pending | null>(null);
  const [open, setOpen] = useState(false);
  const [busy, setBusy] = useState(false);

  const check = async (
    items: TransferItem[],
    nextYear: number,
    confirm: { title: string; text: string; confirmLabel: string },
  ) => {
    if (!user?.id) return;
    const request = transferRequest(items, user.id);
    setBusy(true);
    try {
      const result = await assignmentsApi.transfer(request, false);
      const notices = transferNoticeText(result.notices, nextYear);
      setPending({ request, ...confirm, text: [confirm.text, notices].filter(Boolean).join('\n\n') });
      setOpen(true);
    } catch (e) {
      onError(errorText(e, "Couldn't prepare the transfer. Please try again."));
    } finally {
      setBusy(false);
    }
  };

  const move = async () => {
    if (!pending) return;
    setBusy(true);
    try {
      const result = await assignmentsApi.transfer(pending.request, true);
      if (!result.executed) throw new Error('not executed');
      void queryClient.invalidateQueries({ queryKey: ['assignments'] });
      onDone(result);
    } catch (e) {
      onError(errorText(e, 'The transfer failed. Please try again.'));
    } finally {
      setBusy(false);
      setOpen(false);
    }
  };

  const dialog = (
    <ConfirmDialog
      open={open}
      title={pending?.title ?? ''}
      text={pending?.text ?? ''}
      confirmLabel={pending?.confirmLabel ?? ''}
      confirmColor="primary"
      pending={busy}
      onConfirm={() => void move()}
      onClose={() => setOpen(false)}
    />
  );

  return { check, busy, ready: !!user?.id, dialog };
}
