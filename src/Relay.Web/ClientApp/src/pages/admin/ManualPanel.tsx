import { useRef, useState } from 'react';
import { Alert, Box, Button, Skeleton, Typography } from '@mui/material';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { Link } from 'react-router';
import { MANUAL_MAX_BYTES, manualApi, manualQueryKey } from '../../api/clients/manual';
import { ApiError } from '../../api/http';
import { ConfirmDialog } from '../../components/ConfirmDialog';
import { FileDropZone } from '../../components/FileDropZone';
import { useManualInfo } from '../../hooks/useManualInfo';
import { formatFileSize } from '../../lib/attachmentUpload';
import { formatDateTime } from '../../lib/format';
import { PanelShell, type Notify } from './shared';

function isPdf(file: File) {
  return file.type === 'application/pdf' || file.name.toLowerCase().endsWith('.pdf');
}

/**
 * Admin → App → Manual (super-admins): the one user manual, a PDF on the server. A new upload
 * replaces the old one; while there is one, every user sees "Manual" at the bottom of the side navigation.
 */
export function ManualPanel({ notify }: { notify: Notify }) {
  const qc = useQueryClient();
  const fileInput = useRef<HTMLInputElement>(null);
  const [uploadError, setUploadError] = useState<string | null>(null);
  const [confirmDelete, setConfirmDelete] = useState(false);
  const info = useManualInfo();
  const data = info.data;
  const existed = data?.exists === true;

  const upload = useMutation({
    mutationFn: manualApi.upload,
    onSuccess: (next) => {
      setUploadError(null);
      qc.setQueryData(manualQueryKey, next);
      notify(existed ? 'Manual replaced.' : 'Manual uploaded.');
    },
    onError: (e) => setUploadError(e instanceof ApiError && e.status === 400 ? e.message : "Couldn't upload the manual."),
  });

  const remove = useMutation({
    mutationFn: manualApi.remove,
    onSuccess: (next) => {
      setConfirmDelete(false);
      qc.setQueryData(manualQueryKey, next);
      notify('Manual deleted.');
    },
    onError: () => notify.error("Couldn't delete the manual."),
  });

  function onFiles(files: File[]) {
    if (fileInput.current) fileInput.current.value = '';
    const file = files[0];
    if (!file) return;
    // The server checks again; these only spare a long upload that would be refused.
    if (!isPdf(file)) return setUploadError("The file isn't a PDF. The manual is uploaded as a PDF.");
    if (file.size > MANUAL_MAX_BYTES) return setUploadError(`The file is too large (at most ${formatFileSize(MANUAL_MAX_BYTES)}).`);
    upload.mutate(file);
  }

  return (
    <PanelShell
      title="Manual"
      subtitle="The user manual as a PDF. While it is uploaded, every user sees it at the bottom of the side menu. A new upload replaces the old one."
    >
      {info.isPending ? (
        <Skeleton height={40} />
      ) : info.error || !data ? (
        <Typography variant="body2" sx={{ color: (t) => t.app.data.danger }}>
          Couldn't load the manual's state.
        </Typography>
      ) : (
        <FileDropZone onFiles={onFiles} disabled={upload.isPending} hint={existed ? 'Replaces the current manual.' : 'Uploads as the manual.'}>
          <Typography variant="body2" color={existed ? 'text.primary' : 'text.secondary'}>
            {existed && data.uploadedUtc && data.sizeBytes !== null
              ? `Uploaded ${formatDateTime(data.uploadedUtc)}, ${formatFileSize(data.sizeBytes)}.`
              : "No manual is uploaded, so the menu doesn't show it."}
          </Typography>
          {uploadError && (
            <Alert severity="error" sx={{ mt: 1.5 }} onClose={() => setUploadError(null)}>
              {uploadError} {existed ? 'The manual is unchanged.' : ''}
            </Alert>
          )}
          <Box sx={{ display: 'flex', gap: 1, flexWrap: 'wrap', mt: 1.5 }}>
            <input
              ref={fileInput}
              type="file"
              accept=".pdf,application/pdf"
              hidden
              aria-label="Manual PDF file"
              onChange={(e) => onFiles(Array.from(e.target.files ?? []))}
            />
            <Button variant="contained" size="small" disabled={upload.isPending} onClick={() => fileInput.current?.click()}>
              {upload.isPending ? 'Uploading…' : existed ? 'Replace PDF' : 'Upload PDF'}
            </Button>
            {existed && (
              <>
                <Button size="small" color="inherit" component={Link} to="/manual">
                  View
                </Button>
                <Button size="small" color="inherit" disabled={upload.isPending} onClick={() => setConfirmDelete(true)}>
                  Delete
                </Button>
              </>
            )}
          </Box>
        </FileDropZone>
      )}
      <ConfirmDialog
        open={confirmDelete}
        title="Delete manual"
        text="The manual disappears from the menu for every user. The file is deleted from the server."
        pending={remove.isPending}
        onConfirm={() => remove.mutate()}
        onClose={() => setConfirmDelete(false)}
      />
    </PanelShell>
  );
}
