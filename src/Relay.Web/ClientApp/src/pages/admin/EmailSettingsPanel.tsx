import { useRef, useState } from 'react';
import { Alert, Box, Button, Skeleton, ToggleButton, ToggleButtonGroup, Typography } from '@mui/material';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { emailSettingsApi, type EmailMode } from '../../api/clients/emailSettings';
import { ApiError, saveBlob } from '../../api/http';
import { PanelShell, type Notify } from './shared';

const modes: { value: EmailMode; label: string; hint: string }[] = [
  { value: 'Off', label: 'Off', hint: 'The app sends no email.' },
  { value: 'AllowList', label: 'Allow list', hint: 'Only addresses and domains on the allow list get email.' },
  { value: 'On', label: 'On', hint: 'Every recipient gets email.' },
];

const exampleHint = 'A JSON file: an array of strings, e.g. ["sam@example.com", "@example.com"]. Each entry is an address or a whole domain.';

/** Outgoing mail for the whole app (super-admins only): off, on, or limited to an uploaded allow-list. */
export function EmailSettingsPanel({ notify }: { notify: Notify }) {
  const qc = useQueryClient();
  const fileInput = useRef<HTMLInputElement>(null);
  const [uploadError, setUploadError] = useState<string | null>(null);

  const settings = useQuery({ queryKey: ['email-settings'], queryFn: emailSettingsApi.get });

  const setMode = useMutation({
    mutationFn: emailSettingsApi.setMode,
    onSuccess: (data) => {
      qc.setQueryData(['email-settings'], data);
      notify('Email mode changed.');
    },
    onError: () => notify.error("Couldn't change the email mode."),
  });

  const upload = useMutation({
    mutationFn: emailSettingsApi.uploadAllowList,
    onSuccess: (data) => {
      setUploadError(null);
      qc.setQueryData(['email-settings'], data);
      notify(`Allow list uploaded (${data.allowListCount}).`);
    },
    onError: (e) => {
      // The server's validation report is the point here, so it is shown in full, not as a toast.
      setUploadError(e instanceof ApiError && e.status === 400 ? e.message : "Couldn't upload the list.");
    },
  });

  function onFile(file: File | undefined) {
    if (fileInput.current) fileInput.current.value = '';
    if (file) upload.mutate(file);
  }

  const data = settings.data;
  const current = modes.find((m) => m.value === data?.mode);

  return (
    <PanelShell title="Email" subtitle="Whether the app sends email, and to whom. Applies to the whole app, right away.">
      {settings.isPending ? (
        <Skeleton height={40} />
      ) : settings.error || !data ? (
        <Typography variant="body2" sx={{ color: (t) => t.app.data.danger }}>
          Couldn't load the email settings.
        </Typography>
      ) : (
        <>
          <ToggleButtonGroup
            exclusive
            size="small"
            aria-label="Email mode"
            value={data.mode}
            disabled={setMode.isPending}
            onChange={(_, value: EmailMode | null) => value && value !== data.mode && setMode.mutate(value)}
          >
            {modes.map((m) => (
              <ToggleButton key={m.value} value={m.value} sx={{ px: 2 }}>
                {m.label}
              </ToggleButton>
            ))}
          </ToggleButtonGroup>
          <Typography
            variant="body2"
            sx={{
              color: 'text.secondary',
              mt: 1
            }}>
            {current?.hint}
          </Typography>

          <Box sx={{ mt: 3, pt: 2.5, borderTop: 1, borderColor: 'divider' }}>
            <Typography variant="subtitle2" component="h3">
              Allow list
            </Typography>
            <Typography
              variant="body2"
              sx={{
                color: 'text.secondary',
                mt: 0.5
              }}>
              {data.allowListCount === 0 ? 'The list is empty.' : `Entries on the list: ${data.allowListCount}.`} {exampleHint}
            </Typography>
            {data.mode === 'AllowList' && data.allowListCount === 0 && (
              <Alert severity="warning" sx={{ mt: 1.5 }}>
                The mode is "Allow list" but the list is empty, so no email goes out.
              </Alert>
            )}
            {uploadError && (
              <Alert severity="error" sx={{ mt: 1.5 }} onClose={() => setUploadError(null)}>
                {uploadError} The list is unchanged.
              </Alert>
            )}
            <Box sx={{ display: 'flex', gap: 1, flexWrap: 'wrap', mt: 1.5 }}>
              <input
                ref={fileInput}
                type="file"
                accept=".json,application/json"
                hidden
                aria-label="JSON file with the list"
                onChange={(e) => onFile(e.target.files?.[0])}
              />
              <Button variant="contained" size="small" disabled={upload.isPending} onClick={() => fileInput.current?.click()}>
                Upload list (JSON)
              </Button>
              <Button
                size="small"
                color="inherit"
                disabled={data.allowListCount === 0}
                onClick={() => saveBlob(new Blob([JSON.stringify(data.allowList, null, 2)], { type: 'application/json' }), 'email-allowlist.json')}
              >
                Download current list
              </Button>
            </Box>
          </Box>
        </>
      )}
    </PanelShell>
  );
}
