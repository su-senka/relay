import { useEffect, useRef } from 'react';
import ArrowBackIcon from '@mui/icons-material/ArrowBack';
import { Alert, Box, Button, CircularProgress, Stack, Typography } from '@mui/material';
import { useQuery } from '@tanstack/react-query';
import { useParams } from 'react-router';
import { attachmentsApi } from '../api/clients/attachments';
import { ApiError } from '../api/http';
import { useDocumentTitle } from '../hooks/useDocumentTitle';

function errorMessage(error: unknown): string {
  if (error instanceof ApiError) {
    if (error.status === 403) return 'Nemáte oprávnění otevřít tuto přílohu.';
    if (error.status === 404) return 'Příloha nebyla nalezena.';
    
    if (error.status === 422 || error.status === 503) return error.message;
  }
  return 'Editor se nepodařilo otevřít. Zkuste to prosím znovu.';
}


export function AttachmentEditorPage() {
  const { id } = useParams();
  const attachmentId = Number(id);

  const session = useQuery({
    queryKey: ['attachment-edit-session', attachmentId],
    queryFn: () => attachmentsApi.editSession(attachmentId),
    enabled: Number.isInteger(attachmentId) && attachmentId > 0,
    
    staleTime: 0,
    gcTime: 0,
    retry: false,
  });

  useDocumentTitle(session.data ? `${session.data.fileName} – editace` : 'Editace přílohy');

  const formRef = useRef<HTMLFormElement>(null);

  useEffect(() => {
    if (session.data) formRef.current?.submit();
  }, [session.data]);

  if (session.isPending) {
    return (
      <Stack alignItems="center" justifyContent="center" sx={{ height: '100vh' }}>
        <CircularProgress />
        <Typography variant="body2" color="text.secondary" sx={{ mt: 2 }}>
          Otevírám editor…
        </Typography>
      </Stack>
    );
  }

  if (session.isError) {
    return (
      <Stack alignItems="center" justifyContent="center" spacing={2} sx={{ height: '100vh', px: 2 }}>
        <Alert severity="error">{errorMessage(session.error)}</Alert>
        <Button startIcon={<ArrowBackIcon />} onClick={() => window.close()}>
          Zavřít
        </Button>
      </Stack>
    );
  }

  return (
    <Box sx={{ height: '100vh', display: 'flex', flexDirection: 'column' }}>
      <form ref={formRef} action={session.data.actionUrl} method="post" target="collabora-editor" hidden>
        <input type="hidden" name="access_token" value={session.data.accessToken} />
        <input type="hidden" name="access_token_ttl" value={session.data.accessTokenTtl} />
      </form>
      <iframe
        name="collabora-editor"
        title={session.data.fileName}
        allow="clipboard-read *; clipboard-write *"
        style={{ border: 'none', flex: 1, width: '100%' }}
      />
    </Box>
  );
}
