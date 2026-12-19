import { useId, type FormEvent, type ReactNode } from 'react';
import { Box, Button, Dialog, DialogActions, DialogContent, DialogTitle, Stack } from '@mui/material';

/**
 * One short task in a sheet. It is a real `<form>`, so Enter in a field submits it. Closing is
 * blocked while the save is running, so a half-sent change can't be dismissed by a stray Escape.
 * `secondaryAction` sits on the left of the footer, apart from Cancel / submit: that is where a
 * destructive side action ("Remove deputy") belongs. `restoreFocus={false}` leaves focus where
 * the caller puts it on close (the editor's link dialog returns the caret to the text, not to the
 * toolbar button, so typing goes on).
 */
export function FormDialog({
  open,
  title,
  children,
  submitLabel = 'Save',
  cancelLabel = 'Cancel',
  submitDisabled = false,
  pending = false,
  secondaryAction,
  maxWidth = 'sm',
  restoreFocus = true,
  onSubmit,
  onClose,
}: {
  open: boolean;
  title: string;
  children: ReactNode;
  submitLabel?: string;
  /** "Close" where a red action beside it also says "Cancel …" (a reservation). */
  cancelLabel?: string;
  submitDisabled?: boolean;
  pending?: boolean;
  secondaryAction?: ReactNode;
  maxWidth?: 'xs' | 'sm' | 'md';
  restoreFocus?: boolean;
  onSubmit: () => void;
  onClose: () => void;
}) {
  const titleId = useId();

  const handleSubmit = (event: FormEvent) => {
    event.preventDefault();
    if (!submitDisabled && !pending) onSubmit();
  };

  return (
    <Dialog
      open={open}
      onClose={() => {
        if (!pending) onClose();
      }}
      maxWidth={maxWidth}
      disableRestoreFocus={!restoreFocus}
      fullWidth
      aria-labelledby={titleId}
      slotProps={{ paper: { component: 'form', onSubmit: handleSubmit } }}
    >
      <DialogTitle id={titleId}>{title}</DialogTitle>
      <DialogContent>
        <Stack spacing={2} sx={{ mt: 1 }}>
          {children}
        </Stack>
      </DialogContent>
      <DialogActions>
        {secondaryAction && <Box sx={{ mr: 'auto' }}>{secondaryAction}</Box>}
        <Button onClick={onClose} disabled={pending} color="inherit">
          {cancelLabel}
        </Button>
        <Button type="submit" variant="contained" disabled={submitDisabled || pending}>
          {pending ? 'Saving…' : submitLabel}
        </Button>
      </DialogActions>
    </Dialog>
  );
}
