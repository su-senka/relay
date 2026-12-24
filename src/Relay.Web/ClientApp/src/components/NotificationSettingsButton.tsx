import { useRef, useState } from 'react';
import AttachFileRoundedIcon from '@mui/icons-material/AttachFileRounded';
import ChatBubbleOutlineRoundedIcon from '@mui/icons-material/ChatBubbleOutlineRounded';
import EditNoteRoundedIcon from '@mui/icons-material/EditNoteRounded';
import NotificationsActiveIcon from '@mui/icons-material/NotificationsActive';
import NotificationsOffIcon from '@mui/icons-material/NotificationsOff';
import { Box, IconButton, Popover, Tooltip, Typography } from '@mui/material';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { notificationSettingsApi } from '../api/clients/notificationSettings';
import { NotificationFlag, type NotificationSettingsResponse } from '../api/contracts';
import { useToast } from '../context/toast';
import { SettingsGroup, SwitchRow } from './SettingsGroup';

/**
 * The bell on the assignment detail page: which e-mails this person gets about this assignment.
 * A setting applies the moment it is switched, as in iOS Settings; there is no Save. A failed save
 * puts the switch back and says so.
 */
export function NotificationSettingsButton({ assignmentId }: { assignmentId: number }) {
  const anchorRef = useRef<HTMLButtonElement>(null);
  const [open, setOpen] = useState(false);
  const toast = useToast();
  const queryClient = useQueryClient();
  const queryKey = ['notification-settings', assignmentId];

  const settingsQuery = useQuery({
    queryKey,
    queryFn: () => notificationSettingsApi.get(assignmentId),
    staleTime: 60_000,
  });

  const settings = settingsQuery.data?.settings ?? NotificationFlag.All;
  const onComments = (settings & NotificationFlag.OnComments) !== 0;
  const newAttachments = (settings & NotificationFlag.NewAttachments) !== 0;
  const onTaskChange = (settings & NotificationFlag.OnTaskChange) !== 0;
  const anyActive = onComments || newAttachments || onTaskChange;

  // Quick taps used to race: every save refetched when it finished, that refetch could overwrite a
  // newer tap, and the next tap built its flags from the stale value. Saves now run one at a time
  // (same scope), each from the latest cached value, and only the last one refetches.
  const mutationKey = ['notification-settings', 'save', assignmentId];
  const saveMutation = useMutation({
    mutationKey,
    scope: { id: `notification-settings-${assignmentId}` },
    mutationFn: (flags: number) => notificationSettingsApi.upsert(assignmentId, flags),
    onError: () => toast.error("Couldn't save the notification settings."),
    onSettled: () => {
      if (queryClient.isMutating({ mutationKey }) <= 1) void queryClient.invalidateQueries({ queryKey });
    },
  });

  const toggle = (flag: number, on: boolean) => {
    void queryClient.cancelQueries({ queryKey });
    const current = queryClient.getQueryData<NotificationSettingsResponse>(queryKey)?.settings ?? settings;
    const flags = on ? current | flag : current & ~flag;
    queryClient.setQueryData<NotificationSettingsResponse>(queryKey, { assignmentId, settings: flags });
    saveMutation.mutate(flags);
  };

  return (
    <>
      {/* Not "Notifications": that is the inbox bell in the app bar, and two buttons may not share a name. */}
      <Tooltip title={anyActive ? 'Task notifications (on)' : 'Task notifications (off)'}>
        <IconButton
          ref={anchorRef}
          size="small"
          aria-label={anyActive ? 'Task notifications (on)' : 'Task notifications (off)'}
          aria-haspopup="dialog"
          aria-expanded={open}
          onClick={() => setOpen(true)}
          sx={{ color: 'text.secondary', bgcolor: open ? 'action.hover' : undefined }}
        >
          {anyActive ? <NotificationsActiveIcon fontSize="small" /> : <NotificationsOffIcon fontSize="small" />}
        </IconButton>
      </Tooltip>

      <Popover
        open={open}
        anchorEl={anchorRef.current}
        onClose={() => setOpen(false)}
        anchorOrigin={{ vertical: 'bottom', horizontal: 'right' }}
        transformOrigin={{ vertical: 'top', horizontal: 'right' }}
        slotProps={{ paper: { sx: { mt: 0.75 } } }}
      >
        <Box role="dialog" aria-labelledby="notification-settings-title" sx={{ p: 2, width: 320, maxWidth: 'calc(100vw - 32px)' }}>
          <Typography id="notification-settings-title" variant="subtitle1" component="h2">
            Notifications
          </Typography>
          <Typography
            variant="caption"
            component="p"
            sx={{
              color: 'text.secondary',
              mt: 0.25,
              mb: 1.5
            }}>
            {/* A switch silences the mail and the bell alike. */}
            What we'll send you about this task.
          </Typography>
          <SettingsGroup inset>
            <SwitchRow
              size="small"
              icon={<EditNoteRoundedIcon />}
              label="Task changes"
              description="When someone changes the name, dates, people or other details"
              checked={onTaskChange}
              onChange={(on) => toggle(NotificationFlag.OnTaskChange, on)}
            />
            <SwitchRow
              size="small"
              icon={<ChatBubbleOutlineRoundedIcon />}
              label="Comments"
              description="When someone adds a comment"
              checked={onComments}
              onChange={(on) => toggle(NotificationFlag.OnComments, on)}
            />
            <SwitchRow
              size="small"
              icon={<AttachFileRoundedIcon />}
              label="Attachments"
              description="When an attachment is added"
              checked={newAttachments}
              onChange={(on) => toggle(NotificationFlag.NewAttachments, on)}
            />
          </SettingsGroup>
        </Box>
      </Popover>
    </>
  );
}
