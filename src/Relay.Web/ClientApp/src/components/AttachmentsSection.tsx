import { useRef, useState } from 'react';
import DeleteOutlineIcon from '@mui/icons-material/DeleteOutlined';
import DownloadIcon from '@mui/icons-material/Download';
import EditOutlinedIcon from '@mui/icons-material/EditOutlined';
import InsertDriveFileOutlinedIcon from '@mui/icons-material/InsertDriveFileOutlined';
import LinkRoundedIcon from '@mui/icons-material/LinkRounded';
import UploadFileIcon from '@mui/icons-material/UploadFile';
import VisibilityOutlinedIcon from '@mui/icons-material/VisibilityOutlined';
import {
  Alert,
  Box,
  Button,
  IconButton,
  LinearProgress,
  List,
  ListItemIcon,
  ListItemText,
  Stack,
  Tooltip,
} from '@mui/material';
import { AnimatePresence } from 'motion/react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { attachmentsApi } from '../api/clients/attachments';
import { ApiError, saveBlob } from '../api/http';
import { useUser } from '../auth/useUser';
import { useToast } from '../context/toast';
import { ConfirmDialog } from './ConfirmDialog';
import { EmptyState } from './EmptyState';
import { FileDropZone } from './FileDropZone';
import { FileThumb, MotionListItem } from './FileRow';
import { arrive } from '../lib/arrive';
import { QueryStateGate } from './QueryStateGate';
import { Surface } from './Surface';
import { attachmentErrorMessage as errorMessage, uploadAttachments } from '../lib/attachmentUpload';
import { formatDateTime } from '../lib/format';
import { plural } from '../lib/plural';


const INLINE_EDITABLE_EXTENSIONS = ['.doc', '.docx', '.xls', '.xlsx', '.ppt', '.pptx'];

function isInlineEditable(fileName: string): boolean {
  const dot = fileName.lastIndexOf('.');
  return dot >= 0 && INLINE_EDITABLE_EXTENSIONS.includes(fileName.slice(dot).toLowerCase());
}

const isForbidden = (error: unknown) => error instanceof ApiError && error.status === 403;

/**
 * The assignment's documents. Hidden entirely from someone who may not read them (the API answers
 * the list with 403: they can see the assignment but not its files). Every reader gets the eye
 * and the read-link (both only when the web can show the type) and download; upload, the online-edit pencil and delete need
 * the write rule, the same as editing the assignment, so they show only with `canWrite`.
 * `failedUploads` are the files the create form could not upload ("name (reason)"): the summary
 * names them so they get added again.
 */
export function AttachmentsSection({
  assignmentId,
  year,
  departmentCode,
  canWrite,
  failedUploads = [],
}: {
  assignmentId: number;
  year: number;
  departmentCode: number;
  canWrite: boolean;
  failedUploads?: string[];
}) {
  const { data: user } = useUser();
  const toast = useToast();
  const queryClient = useQueryClient();
  const fileInput = useRef<HTMLInputElement>(null);
  const [attachmentToDelete, setAttachmentToDelete] = useState<number | null>(null);
  const [uploadProgress, setUploadProgress] = useState<{ done: number; total: number } | null>(null);
  // The files on their way up, shown as rows until the list holds them.
  const [uploads, setUploads] = useState<{ key: string; file: File }[]>([]);
  const [uploadSummary, setUploadSummary] = useState<{ severity: 'success' | 'warning'; message: string } | null>(() =>
    failedUploads.length > 0
      ? {
          severity: 'warning',
          message: `The task was created, but ${plural(failedUploads.length, ['this attachment', 'these attachments'])} didn't upload: ${failedUploads.join(', ')}. Please add ${failedUploads.length === 1 ? 'it' : 'them'} again.`,
        }
      : null,
  );

  const attachments = useQuery({
    queryKey: ['attachments', assignmentId],
    queryFn: () => attachmentsApi.forAssignment(assignmentId),
  });

  const invalidate = () => {
    queryClient.invalidateQueries({ queryKey: ['attachments', assignmentId] });

    queryClient.invalidateQueries({ queryKey: ['changes', assignmentId] });
  };




  const uploadMutation = useMutation({
    mutationFn: (files: File[]) =>
      uploadAttachments(files, { assignmentId, authorGuid: user?.id ?? '', year, departmentCode }, (done, total) =>
        setUploadProgress({ done, total }),
      ),
    onSuccess: (failures, files) => {
      invalidate();
      const ok = files.length - failures.length;
      if (failures.length === 0) {
        setUploadSummary(
          files.length > 1
            ? { severity: 'success', message: `Uploaded ${ok} ${plural(ok, ['file', 'files'])}.` }
            : null,
        );
      } else {
        setUploadSummary({
          severity: 'warning',
          message: `Uploaded ${ok} of ${files.length}. Failed: ${failures.join(', ')}.`,
        });
      }
    },
    onSettled: async () => {
      // The rows of the files on their way up go only once the list has the uploaded ones, so
      // nothing blinks out in between.
      await queryClient.invalidateQueries({ queryKey: ['attachments', assignmentId] });
      setUploads([]);
      setUploadProgress(null);
    },
  });

  const upload = (files: File[]) => {
    setUploadSummary(null);
    const batch = Date.now();
    setUploads(files.map((file, i) => ({ key: `${batch}-${i}`, file })));
    uploadMutation.mutate(files);
  };

  // The in-app viewer: it signs a person in first and shows only to someone who can read the task,
  // so the link is never a public one.
  const copyReadLink = async (id: number) => {
    try {
      await navigator.clipboard.writeText(`${window.location.origin}/attachments/${id}/view`);
      toast('Link copied.');
    } catch {
      toast.error("Couldn't copy.");
    }
  };

  const downloadMutation = useMutation({
    mutationFn: async (id: number) => {
      const { blob, fileName } = await attachmentsApi.download(id);
      saveBlob(blob, fileName);
    },
  });

  const deleteMutation = useMutation({
    mutationFn: (id: number) => attachmentsApi.remove(id),
    onSuccess: invalidate,
    onSettled: () => setAttachmentToDelete(null),
  });

  const onFilePicked = (files: FileList | null) => {
    if (files && files.length > 0) upload(Array.from(files));

    if (fileInput.current) fileInput.current.value = '';
  };

  const uploadLabel = uploadProgress
    ? `Uploading ${uploadProgress.done}/${uploadProgress.total}…`
    : 'Upload attachments';

  const visible = attachments.data?.attachments.filter((a) => !a.isHidden) ?? [];
  const mutationError = uploadMutation.error ?? downloadMutation.error ?? deleteMutation.error;

  if (isForbidden(attachments.error)) return null;

  return (
    <FileDropZone onFiles={upload} disabled={!canWrite || uploadMutation.isPending} hint="They upload to the task right away.">
      <Surface
        title="Attachments"
        action={
          canWrite && (
            <Button
              size="small"
              variant="outlined"
              startIcon={<UploadFileIcon />}
              disabled={uploadMutation.isPending}
              onClick={() => fileInput.current?.click()}
            >
              {uploadLabel}
            </Button>
          )
        }
      >
        {canWrite && (
          <input
            ref={fileInput}
            type="file"
            hidden
            multiple
            onChange={(e) => onFilePicked(e.target.files)}
          />
        )}

        {mutationError !== null && (
          <Alert severity="error" sx={{ mb: 2 }}>
            {errorMessage(mutationError)}
          </Alert>
        )}

        {uploadSummary !== null && (
          <Alert severity={uploadSummary.severity} sx={{ mb: 2 }} onClose={() => setUploadSummary(null)}>
            {uploadSummary.message}
          </Alert>
        )}

        {uploads.length > 0 && (
          <List dense disablePadding aria-label="Uploading attachments" sx={{ mb: visible.length > 0 ? 1 : 0 }}>
            <AnimatePresence>
              {uploads.map(({ key, file }, index) => {
                const done = uploadProgress?.done ?? 0;
                const state = index < done ? 'Uploaded' : index === done ? 'Uploading…' : 'Waiting';
                return (
                  <MotionListItem key={key} {...arrive(index)} sx={{ alignItems: 'flex-start' }}>
                    <ListItemIcon sx={{ minWidth: '2.25rem', mt: 1 }}>
                      <FileThumb file={file} />
                    </ListItemIcon>
                    <Box sx={{ flexGrow: 1, minWidth: 0, my: 0.5 }}>
                      <ListItemText
                        sx={{ m: 0 }}
                        primary={file.name}
                        secondary={state}
                        slotProps={{ primary: { sx: { overflowWrap: 'anywhere' } } }}
                      />
                      <LinearProgress
                        aria-label={`${file.name}: ${state}`}
                        variant={index === done ? 'indeterminate' : 'determinate'}
                        value={index < done ? 100 : 0}
                        sx={{ mt: 0.75, height: 2, borderRadius: 1 }}
                      />
                    </Box>
                  </MotionListItem>
                );
              })}
            </AnimatePresence>
          </List>
        )}

        <QueryStateGate isPending={attachments.isPending} error={attachments.error}>
          {visible.length === 0 ? (
            uploads.length > 0 ? null : (
              <EmptyState compact message="The task has no attachments." />
            )
          ) : (
            <List dense disablePadding>
              {/* A newly uploaded file springs in; the ones already there don't move on first paint. */}
              <AnimatePresence initial={false}>
                {visible.map((attachment, index) => (
                  // The buttons sit in the row's flow, not over it (MUI's secondaryAction is absolutely
                  // placed and ran over the file name at 375px and at 200% text); when the name needs
                  // the width, they wrap under it.
                  <MotionListItem key={attachment.id} {...arrive(0)} divider={index < visible.length - 1} sx={{ alignItems: 'flex-start' }}>
                    <ListItemIcon sx={{ minWidth: '2.25rem', mt: 1 }}>
                      <InsertDriveFileOutlinedIcon fontSize="small" />
                    </ListItemIcon>
                    <Box sx={{ flexGrow: 1, minWidth: 0, display: 'flex', flexWrap: 'wrap', alignItems: 'center', columnGap: 1 }}>
                      <ListItemText
                        sx={{ flex: '1 1 12rem', minWidth: 0, my: 0.5 }}
                        primary={attachment.safeFileName}
                        slotProps={{ primary: { sx: { overflowWrap: 'anywhere' } } }}
                        secondary={
                          <>
                            {attachment.authorCommonName || 'Unknown author'} ·{' '}
                            <Box component="span" sx={{ whiteSpace: 'nowrap' }}>
                              {formatDateTime(attachment.dateInserted)}
                            </Box>
                          </>
                        }
                      />
                      <Stack direction="row" spacing={0.5} sx={{ ml: 'auto', flexShrink: 0 }}>
                        {attachment.viewMode && (
                          <Tooltip title="View">
                            <IconButton
                              size="small"
                              onClick={() =>
                                window.open(`/attachments/${attachment.id}/view`, '_blank', 'noopener')
                              }
                            >
                              <VisibilityOutlinedIcon fontSize="small" />
                            </IconButton>
                          </Tooltip>
                        )}
                        {attachment.viewMode && (
                          <Tooltip title="Copy read-only link">
                            <IconButton size="small" onClick={() => copyReadLink(attachment.id)}>
                              <LinkRoundedIcon fontSize="small" />
                            </IconButton>
                          </Tooltip>
                        )}
                        {canWrite && isInlineEditable(attachment.safeFileName) && (
                          <Tooltip title="Edit online">
                            <IconButton
                              size="small"
                              onClick={() =>
                                window.open(`/attachments/${attachment.id}/edit`, '_blank', 'noopener')
                              }
                            >
                              <EditOutlinedIcon fontSize="small" />
                            </IconButton>
                          </Tooltip>
                        )}
                        <Tooltip title="Download">
                          <IconButton
                            size="small"
                            onClick={() => downloadMutation.mutate(attachment.id)}
                            disabled={downloadMutation.isPending}
                          >
                            <DownloadIcon fontSize="small" />
                          </IconButton>
                        </Tooltip>
                        {canWrite && (
                          <Tooltip title="Delete attachment">
                            <IconButton
                              size="small"
                              onClick={() => setAttachmentToDelete(attachment.id)}
                              disabled={deleteMutation.isPending}
                            >
                              <DeleteOutlineIcon fontSize="small" />
                            </IconButton>
                          </Tooltip>
                        )}
                      </Stack>
                    </Box>
                  </MotionListItem>
                ))}
              </AnimatePresence>
            </List>
          )}
        </QueryStateGate>

        <ConfirmDialog
          open={attachmentToDelete !== null}
          title="Delete attachment"
          text="Delete this attachment?"
          onConfirm={() => attachmentToDelete !== null && deleteMutation.mutate(attachmentToDelete)}
          onClose={() => setAttachmentToDelete(null)}
        />
      </Surface>
    </FileDropZone>
  );
}
