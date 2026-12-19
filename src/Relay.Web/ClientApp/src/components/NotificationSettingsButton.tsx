import { useRef, useState } from 'react';
import NotificationsActiveIcon from '@mui/icons-material/NotificationsActive';
import NotificationsOffIcon from '@mui/icons-material/NotificationsOff';
import {
  Box,
  Button,
  Checkbox,
  FormControlLabel,
  FormGroup,
  IconButton,
  Paper,
  Popover,
  Snackbar,
  Tooltip,
  Typography,
} from '@mui/material';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { notificationSettingsApi } from '../api/clients/notificationSettings';
import { NotificationFlag } from '../api/contracts';

export function NotificationSettingsButton({ assignmentId }: { assignmentId: number }) {
  const anchorRef = useRef<HTMLButtonElement>(null);
  const [open, setOpen] = useState(false);
  const [snackbar, setSnackbar] = useState<string | null>(null);
  const queryClient = useQueryClient();

  const settingsQuery = useQuery({
    queryKey: ['notification-settings', assignmentId],
    queryFn: () => notificationSettingsApi.get(assignmentId),
    staleTime: 60_000,
  });

  const settings = settingsQuery.data?.settings ?? NotificationFlag.All;
  const onComments = (settings & NotificationFlag.OnComments) !== 0;
  const newAttachments = (settings & NotificationFlag.NewAttachments) !== 0;
  const anyActive = onComments || newAttachments;

  const [draftComments, setDraftComments] = useState(true);
  const [draftAttachments, setDraftAttachments] = useState(true);

  const handleOpen = () => {
    setDraftComments(onComments);
    setDraftAttachments(newAttachments);
    setOpen(true);
  };

  const saveMutation = useMutation({
    mutationFn: () => {
      let flags = 0;
      if (draftComments) flags |= NotificationFlag.OnComments;
      if (draftAttachments) flags |= NotificationFlag.NewAttachments;
      return notificationSettingsApi.upsert(assignmentId, flags);
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['notification-settings', assignmentId] });
      setOpen(false);
      setSnackbar('Nastavení oznámení bylo uloženo.');
    },
    onError: () => setSnackbar('Nepodařilo se uložit nastavení oznámení.'),
  });

  return (
    <>
      <Tooltip title={anyActive ? 'Oznámení (aktivní)' : 'Oznámení (vypnuta)'}>
        <IconButton ref={anchorRef} size="small" onClick={handleOpen} color={anyActive ? 'primary' : 'default'}>
          {anyActive ? <NotificationsActiveIcon fontSize="small" /> : <NotificationsOffIcon fontSize="small" />}
        </IconButton>
      </Tooltip>

      <Popover
        open={open}
        anchorEl={anchorRef.current}
        onClose={() => setOpen(false)}
        anchorOrigin={{ vertical: 'bottom', horizontal: 'left' }}
      >
        <Paper sx={{ p: 2, minWidth: 220 }}>
          <Typography variant="subtitle2" sx={{ mb: 1 }}>
            E-mailová oznámení
          </Typography>
          <FormGroup>
            <FormControlLabel
              control={
                <Checkbox
                  size="small"
                  checked={draftComments}
                  onChange={(e) => setDraftComments(e.target.checked)}
                />
              }
              label="Komentáře"
            />
            <FormControlLabel
              control={
                <Checkbox
                  size="small"
                  checked={draftAttachments}
                  onChange={(e) => setDraftAttachments(e.target.checked)}
                />
              }
              label="Přílohy"
            />
          </FormGroup>
          <Box sx={{ mt: 1.5, display: 'flex', justifyContent: 'flex-end' }}>
            <Button
              size="small"
              variant="contained"
              onClick={() => saveMutation.mutate()}
              disabled={saveMutation.isPending}
            >
              Uložit
            </Button>
          </Box>
        </Paper>
      </Popover>

      <Snackbar
        open={snackbar !== null}
        autoHideDuration={3000}
        onClose={() => setSnackbar(null)}
        message={snackbar}
      />
    </>
  );
}
