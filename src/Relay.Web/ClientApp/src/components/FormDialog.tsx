import type { ReactNode } from 'react';
import { Button, Dialog, DialogActions, DialogContent, DialogTitle, Stack } from '@mui/material';


export function FormDialog({
  open,
  title,
  children,
  submitLabel = 'Uložit',
  submitDisabled = false,
  pending = false,
  onSubmit,
  onClose,
}: {
  open: boolean;
  title: string;
  children: ReactNode;
  submitLabel?: string;
  submitDisabled?: boolean;
  pending?: boolean;
  onSubmit: () => void;
  onClose: () => void;
}) {
  return (
    <Dialog open={open} onClose={onClose} maxWidth="sm" fullWidth>
      <DialogTitle>{title}</DialogTitle>
      <DialogContent>
        <Stack spacing={2} sx={{ mt: 1 }}>
          {children}
        </Stack>
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose}>Zrušit</Button>
        <Button variant="contained" disabled={submitDisabled || pending} onClick={onSubmit}>
          {pending ? 'Ukládám…' : submitLabel}
        </Button>
      </DialogActions>
    </Dialog>
  );
}
