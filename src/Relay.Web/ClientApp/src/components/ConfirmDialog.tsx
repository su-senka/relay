import { useId } from 'react';
import { Button, Dialog, DialogActions, DialogContent, DialogContentText, DialogTitle } from '@mui/material';

/**
 * A question with two answers. The title is the action, the confirm button repeats its verb.
 * When the action is destructive the safe answer (Cancel) holds the focus, so an Enter pressed by
 * reflex doesn't delete anything. Use `cancelLabel` when "Cancel" would be ambiguous next to the
 * confirm label ("Cancel reservation" / "Keep").
 */
export function ConfirmDialog({
  open,
  title,
  text,
  confirmLabel = 'Delete',
  confirmColor = 'error',
  cancelLabel = 'Cancel',
  pending = false,
  onConfirm,
  onClose,
}: {
  open: boolean;
  title: string;
  text: string;
  confirmLabel?: string;
  confirmColor?: 'error' | 'primary' | 'warning';
  cancelLabel?: string;
  pending?: boolean;
  onConfirm: () => void;
  onClose: () => void;
}) {
  const titleId = useId();
  const textId = useId();

  return (
    <Dialog
      open={open}
      onClose={() => {
        if (!pending) onClose();
      }}
      maxWidth="xs"
      fullWidth
      aria-labelledby={titleId}
      aria-describedby={textId}
    >
      <DialogTitle id={titleId}>{title}</DialogTitle>
      <DialogContent>
        {/* pre-line: a text may list several items, one per line. */}
        <DialogContentText id={textId} sx={{ whiteSpace: 'pre-line' }}>
          {text}
        </DialogContentText>
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose} disabled={pending} color="inherit" autoFocus={confirmColor === 'error'}>
          {cancelLabel}
        </Button>
        <Button color={confirmColor} variant="contained" onClick={onConfirm} disabled={pending}>
          {confirmLabel}
        </Button>
      </DialogActions>
    </Dialog>
  );
}
