import { Skeleton, Typography } from '@mui/material';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { notificationSwitchesApi } from '../../api/clients/mentionSettings';
import { SettingsGroup, SwitchRow } from '../../components/SettingsGroup';
import { PanelShell, type Notify } from './shared';

/** App-wide notification switches. */
export function NotificationSwitchesPanel({ notify }: { notify: Notify }) {
  const qc = useQueryClient();
  const switches = useQuery({ queryKey: ['notification-switches'], queryFn: notificationSwitchesApi.get });

  const set = useMutation({
    mutationFn: notificationSwitchesApi.set,
    onSuccess: (data) => {
      qc.setQueryData(['notification-switches'], data);
      // Profile shows its own switch only while this one is on.
      void qc.invalidateQueries({ queryKey: ['profile', 'notifications'] });
      notify(data.mentionNotices ? 'Mention notifications are on.' : 'Mention notifications are off.');
    },
    onError: () => notify.error("Couldn't save the setting."),
  });

  return (
    <PanelShell title="Notifications" subtitle="Applies to the whole app, right away.">
      {switches.isPending ? (
        <Skeleton height={56} />
      ) : switches.error || !switches.data ? (
        <Typography variant="body2" sx={{ color: (t) => t.app.data.danger }}>
          Couldn't load the notification settings.
        </Typography>
      ) : (
        <SettingsGroup>
          <SwitchRow
            label="Mention notifications"
            description="Off: nobody is notified that they were mentioned. Mentions in text and adding as Informed still work."
            checked={switches.data.mentionNotices}
            disabled={set.isPending}
            onChange={(on) => set.mutate(on)}
          />
        </SettingsGroup>
      )}
    </PanelShell>
  );
}
