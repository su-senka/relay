import { useEffect, useRef, useState } from 'react';
import BlockRoundedIcon from '@mui/icons-material/BlockRounded';
import ErrorOutlineRoundedIcon from '@mui/icons-material/ErrorOutlineRounded';
import LinkOffRoundedIcon from '@mui/icons-material/LinkOffRounded';
import type { SvgIconComponent } from '@mui/icons-material';
import { Box, Button, CircularProgress, Stack, Typography } from '@mui/material';
import { useQuery } from '@tanstack/react-query';
import { useParams } from 'react-router';
import { attachmentsApi } from '../api/clients/attachments';
import { ApiError } from '../api/http';
import { AppMark } from '../components/AppMark';
import { Unavailable } from '../components/Unavailable';
import { useDocumentTitle } from '../hooks/useDocumentTitle';

interface Failure {
  icon: SvgIconComponent;
  title: string;
  message: string;
  /** Worth another try (a server hiccup), as opposed to a permanent no. */
  retry: boolean;
}

export type AttachmentPageMode = 'edit' | 'view';

function failure(error: unknown, mode: AttachmentPageMode): Failure {
  const view = mode === 'view';
  if (error instanceof ApiError) {
    if (error.status === 403)
      return {
        icon: BlockRoundedIcon,
        title: "You don't have access to the attachment",
        message: view
          ? 'Only people who see its task can view the attachment.'
          : 'Only people who may edit its task can edit the attachment.',
        retry: false,
      };
    if (error.status === 404)
      return { icon: LinkOffRoundedIcon, title: 'Attachment not available', message: "The attachment doesn't exist or was deleted.", retry: false };
    // The server explains these (an unsupported format, the editor being down) in words for people.
    if (error.status === 422)
      return { icon: ErrorOutlineRoundedIcon, title: view ? "The attachment can't be viewed" : "The attachment can't be edited", message: error.message, retry: false };
    if (error.status === 503) return { icon: ErrorOutlineRoundedIcon, title: 'The editor is unavailable', message: error.message, retry: true };
  }
  return {
    icon: ErrorOutlineRoundedIcon,
    title: view ? "Couldn't open the attachment" : "Couldn't open the editor",
    message: 'Please try again.',
    retry: true,
  };
}

/**
 * What the browser may render for a native view, by extension only. The stored content type is
 * whatever the uploader's browser claimed, and a blob URL is same-origin: a ".txt" stored as
 * text/html must never become a page. Text is not rendered from a blob at all (see NativeView).
 */
const NATIVE_TYPES: Record<string, string> = {
  '.pdf': 'application/pdf',
  '.png': 'image/png',
  '.jpg': 'image/jpeg',
  '.jpeg': 'image/jpeg',
  '.gif': 'image/gif',
  '.webp': 'image/webp',
  '.txt': 'text/plain',
};

function extensionOf(fileName: string): string {
  const dot = fileName.lastIndexOf('.');
  return dot < 0 ? '' : fileName.slice(dot).toLowerCase();
}

function readText(blob: Blob): Promise<string> {
  return new Promise((resolve, reject) => {
    const reader = new FileReader();
    reader.onload = () => resolve(String(reader.result));
    reader.onerror = () => reject(reader.error);
    reader.readAsText(blob);
  });
}

type NativeContent = { kind: 'text'; text: string } | { kind: 'image'; url: string };

/**
 * A PDF is framed from a real URL (Relay.Web forwards it to the download with `inline=true`), not a blob:
 * a blob document inherits the app's CSP, whose object-src 'none' stops Chrome's PDF viewer.
 */
function attachmentPdfUrl(attachmentId: number) {
  return `/files/attachments/${attachmentId}`;
}

/** A PDF, image or text file shown by the browser itself, read-only. */
function NativeView({ attachmentId, fileName }: { attachmentId: number; fileName: string }) {
  const [revoke, setRevoke] = useState<string | null>(null);
  const pdf = NATIVE_TYPES[extensionOf(fileName)] === 'application/pdf';
  const content = useQuery({
    queryKey: ['attachment-native', attachmentId],
    enabled: !pdf,
    queryFn: async (): Promise<NativeContent> => {
      const { blob } = await attachmentsApi.download(attachmentId);
      const type = NATIVE_TYPES[extensionOf(fileName)];
      if (type === 'text/plain') return { kind: 'text', text: await readText(blob) };
      const url = URL.createObjectURL(new Blob([blob], { type }));
      setRevoke(url);
      return { kind: 'image', url };
    },
    staleTime: Infinity,
    gcTime: 0,
    retry: false,
  });

  useEffect(() => () => {
    if (revoke) URL.revokeObjectURL(revoke);
  }, [revoke]);

  if (pdf) {
    return <iframe title={`Preview: ${fileName}`} src={attachmentPdfUrl(attachmentId)} style={{ border: 'none', flex: 1, width: '100%' }} />;
  }
  if (content.isError) {
    const failed = failure(content.error, 'view');
    return <Unavailable icon={failed.icon} title={failed.title} message={failed.message} />;
  }
  if (!content.data) {
    return (
      <Stack
        role="status"
        sx={{
          alignItems: 'center',
          justifyContent: 'center',
          flex: 1
        }}>
        <CircularProgress size={28} aria-label="Loading attachment" />
      </Stack>
    );
  }
  if (content.data.kind === 'text') {
    return (
      <Box
        component="pre"
        sx={{ flex: 1, m: 0, p: { xs: 2, sm: 3 }, overflow: 'auto', whiteSpace: 'pre-wrap', overflowWrap: 'anywhere', typography: 'body2', fontFamily: 'monospace', bgcolor: 'background.paper' }}
      >
        {content.data.text}
      </Box>
    );
  }
  return (
    <Box sx={{ flex: 1, minHeight: 0, display: 'flex', alignItems: 'center', justifyContent: 'center', p: 2, overflow: 'auto' }}>
      <Box component="img" src={content.data.url} alt={fileName} sx={{ maxWidth: '100%', maxHeight: '100%', objectFit: 'contain' }} />
    </Box>
  );
}

/**
 * The tab was opened from the task's attachments, so closing it returns there. A tab the browser
 * won't let a script close (opened by hand, or navigated in) goes to the task list instead.
 */
function closeEditor() {
  window.close();
  window.setTimeout(() => {
    if (!window.closed) window.location.assign('/assignments');
  }, 200);
}

/**
 * One attachment open full window. A slim title bar names the document and offers the way out;
 * everything else is the editor's own. `edit` (the pencil) opens Collabora; `view` (the eye, also
 * the shareable read link) opens Collabora read-only, or shows a PDF / image / text file natively.
 * Saving is the editor's (WOPI) job.
 */
export function AttachmentEditorPage({ mode = 'edit' }: { mode?: AttachmentPageMode }) {
  const { id } = useParams();
  const attachmentId = Number(id);
  const valid = Number.isInteger(attachmentId) && attachmentId > 0;

  const session = useQuery({
    queryKey: ['attachment-edit-session', attachmentId, mode],
    queryFn: () => attachmentsApi.editSession(attachmentId, mode),
    enabled: valid,
    // A session token is single-use and short-lived: never cache or reuse one.
    staleTime: 0,
    gcTime: 0,
    retry: false,
  });

  const failed = !valid
    ? failure(new ApiError(404, ''), mode)
    : session.isError
      ? failure(session.error, mode)
      : null;
  const suffix = mode === 'view' ? 'view' : 'edit';
  useDocumentTitle(session.data ? `${session.data.fileName} – ${suffix}` : failed ? failed.title : 'Opening attachment');

  const collabora = session.data?.kind !== 'native';
  const formRef = useRef<HTMLFormElement>(null);
  useEffect(() => {
    if (session.data && collabora) formRef.current?.submit();
  }, [session.data, collabora]);

  if (failed) {
    return (
      <Box sx={{ minHeight: '100vh', bgcolor: 'background.default', px: 2, py: 1 }}>
        <Unavailable
          icon={failed.icon}
          title={failed.title}
          message={failed.message}
          action={
            <Stack direction="row" spacing={1} sx={{
              justifyContent: 'center'
            }}>
              {failed.retry && (
                <Button variant="contained" onClick={() => void session.refetch()}>
                  Try again
                </Button>
              )}
              <Button variant={failed.retry ? 'text' : 'contained'} color={failed.retry ? 'inherit' : 'primary'} onClick={closeEditor}>
                Close
              </Button>
            </Stack>
          }
        />
      </Box>
    );
  }

  if (!session.data) {
    return (
      <Stack
        spacing={2}
        role="status"
        sx={{
          alignItems: 'center',
          justifyContent: 'center',
          height: '100vh',
          bgcolor: 'background.default'
        }}>
        <CircularProgress size={28} aria-hidden />
        <Typography variant="body2" sx={{
          color: 'text.secondary'
        }}>
          Opening attachment…
        </Typography>
      </Stack>
    );
  }

  return (
    <Box sx={{ height: '100vh', display: 'flex', flexDirection: 'column', bgcolor: 'background.default' }}>
      <Stack
        component="header"
        direction="row"
        spacing={1.5}
        sx={[{
          alignItems: 'center'
        }, (t) => ({
          minHeight: 48,
          py: 0.75,
          flexShrink: 0,
          px: { xs: 1.5, sm: 2 },
          borderBottom: 1,
          borderColor: 'divider',
          bgcolor: t.app.materials.chrome,
          backdropFilter: t.app.blur,
          WebkitBackdropFilter: t.app.blur,
        })]}>
        <AppMark size={24} />
        <Typography variant="subtitle2" component="h1" sx={{ minWidth: 0, flexGrow: 1, overflowWrap: 'anywhere' }}>
          {session.data.fileName}
        </Typography>
        <Button size="small" color="inherit" onClick={closeEditor} sx={{ bgcolor: 'action.hover', px: 1.75, flexShrink: 0 }}>
          Close
        </Button>
      </Stack>
      {collabora ? (
        <>
          <form ref={formRef} action={session.data.actionUrl ?? ''} method="post" target="collabora-editor" hidden>
            <input type="hidden" name="access_token" value={session.data.accessToken ?? ''} />
            <input type="hidden" name="access_token_ttl" value={session.data.accessTokenTtl ?? ''} />
          </form>
          <iframe
            name="collabora-editor"
            title={`Editor: ${session.data.fileName}`}
            allow="clipboard-read *; clipboard-write *"
            style={{ border: 'none', flex: 1, width: '100%' }}
          />
        </>
      ) : (
        <NativeView attachmentId={attachmentId} fileName={session.data.fileName} />
      )}
    </Box>
  );
}
