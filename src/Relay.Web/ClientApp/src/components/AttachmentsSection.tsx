import { useRef, useState } from 'react';
import DeleteOutlineIcon from '@mui/icons-material/DeleteOutline';
import DownloadIcon from '@mui/icons-material/Download';
import EditOutlinedIcon from '@mui/icons-material/EditOutlined';
import InsertDriveFileOutlinedIcon from '@mui/icons-material/InsertDriveFileOutlined';
import UploadFileIcon from '@mui/icons-material/UploadFile';
import {
  Alert,
  Button,
  IconButton,
  List,
  ListItem,
  ListItemIcon,
  ListItemText,
  Paper,
  Stack,
  Tooltip,
  Typography,
} from '@mui/material';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { attachmentsApi } from '../api/clients/attachments';
import { ApiError, saveBlob } from '../api/http';
import { useUser } from '../auth/useUser';
import { ConfirmDialog } from './ConfirmDialog';
import { EmptyState } from './EmptyState';
import { QueryStateGate } from './QueryStateGate';
import { formatDateTime } from '../lib/format';


const INLINE_EDITABLE_EXTENSIONS = ['.doc', '.docx', '.xls', '.xlsx', '.ppt', '.pptx'];

function isInlineEditable(fileName: string): boolean {
  const dot = fileName.lastIndexOf('.');
  return dot >= 0 && INLINE_EDITABLE_EXTENSIONS.includes(fileName.slice(dot).toLowerCase());
}

function errorMessage(error: unknown): string {
  if (error instanceof ApiError) {
    if (error.status === 403) {
      return 'Nemáte oprávnění pracovat s přílohami tohoto úkolu.';
    }
    if (error.status === 409) {
      return 'Příloha se stejným názvem již existuje.';
    }
    
    if (error.status === 400) {
      return error.message;
    }
  }
  return 'Operace se nezdařila. Zkuste to prosím znovu.';
}


export function AttachmentsSection({
  assignmentId,
  year,
  departmentCode,
}: {
  assignmentId: number;
  year: number;
  departmentCode: number;
}) {
  const { data: user } = useUser();
  const queryClient = useQueryClient();
  const fileInput = useRef<HTMLInputElement>(null);
  const [attachmentToDelete, setAttachmentToDelete] = useState<number | null>(null);
  const [uploadProgress, setUploadProgress] = useState<{ done: number; total: number } | null>(null);
  const [uploadSummary, setUploadSummary] = useState<{ severity: 'success' | 'warning'; message: string } | null>(null);

  const attachments = useQuery({
    queryKey: ['attachments', assignmentId],
    queryFn: () => attachmentsApi.forAssignment(assignmentId),
  });

  const invalidate = () => {
    queryClient.invalidateQueries({ queryKey: ['attachments', assignmentId] });
    
    queryClient.invalidateQueries({ queryKey: ['changes', assignmentId] });
  };

  
  
  
  const uploadMutation = useMutation({
    mutationFn: async (files: File[]) => {
      const failures: string[] = [];
      setUploadProgress({ done: 0, total: files.length });
      for (let i = 0; i < files.length; i += 1) {
        try {
          await attachmentsApi.upload(files[i], {
            dateInserted: new Date().toISOString(),
            assignmentId,
            authorGuid: user?.id ?? '',
            year,
            departmentCode,
            overwrite: false,
          });
        } catch (error) {
          failures.push(`${files[i].name} (${errorMessage(error)})`);
        }
        setUploadProgress({ done: i + 1, total: files.length });
      }
      return failures;
    },
    onSuccess: (failures, files) => {
      invalidate();
      const ok = files.length - failures.length;
      if (failures.length === 0) {
        
        setUploadSummary(files.length > 1 ? { severity: 'success', message: `Nahráno ${ok} souborů.` } : null);
      } else {
        setUploadSummary({
          severity: 'warning',
          message: `Nahráno ${ok} z ${files.length}. Nepodařilo se: ${failures.join(', ')}.`,
        });
      }
    },
    onSettled: () => setUploadProgress(null),
  });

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
    if (files && files.length > 0) {
      setUploadSummary(null);
      uploadMutation.mutate(Array.from(files));
    }
    
    if (fileInput.current) fileInput.current.value = '';
  };

  const uploadLabel = uploadProgress
    ? `Nahrávám ${uploadProgress.done}/${uploadProgress.total}…`
    : 'Nahrát přílohy';

  const visible = attachments.data?.attachments.filter((a) => !a.isHidden) ?? [];
  const mutationError = uploadMutation.error ?? downloadMutation.error ?? deleteMutation.error;

  return (
    <Paper variant="outlined" sx={{ p: 2.5 }}>
      <Stack direction="row" alignItems="center" justifyContent="space-between" sx={{ mb: 1.5 }}>
        <Typography variant="subtitle1">Přílohy</Typography>
        <Button
          size="small"
          variant="outlined"
          startIcon={<UploadFileIcon />}
          disabled={uploadMutation.isPending}
          onClick={() => fileInput.current?.click()}
        >
          {uploadLabel}
        </Button>
        <input
          ref={fileInput}
          type="file"
          hidden
          multiple
          onChange={(e) => onFilePicked(e.target.files)}
        />
      </Stack>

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

      <QueryStateGate isPending={attachments.isPending} error={attachments.error}>
        {visible.length === 0 ? (
          <EmptyState message="Úkol nemá žádné přílohy." />
        ) : (
          <List dense disablePadding>
            {visible.map((attachment) => (
              <ListItem
                key={attachment.id}
                divider
                secondaryAction={
                  <Stack direction="row" spacing={0.5}>
                    {isInlineEditable(attachment.safeFileName) && (
                      <Tooltip title="Upravit online">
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
                    <Tooltip title="Stáhnout">
                      <IconButton
                        size="small"
                        onClick={() => downloadMutation.mutate(attachment.id)}
                        disabled={downloadMutation.isPending}
                      >
                        <DownloadIcon fontSize="small" />
                      </IconButton>
                    </Tooltip>
                    <Tooltip title="Smazat přílohu">
                      <IconButton
                        size="small"
                        onClick={() => setAttachmentToDelete(attachment.id)}
                        disabled={deleteMutation.isPending}
                      >
                        <DeleteOutlineIcon fontSize="small" />
                      </IconButton>
                    </Tooltip>
                  </Stack>
                }
              >
                <ListItemIcon sx={{ minWidth: 36 }}>
                  <InsertDriveFileOutlinedIcon fontSize="small" />
                </ListItemIcon>
                <ListItemText
                  primary={attachment.safeFileName}
                  secondary={`${attachment.authorCommonName || 'Neznámý autor'} · ${formatDateTime(attachment.dateInserted)}`}
                />
              </ListItem>
            ))}
          </List>
        )}
      </QueryStateGate>

      <ConfirmDialog
        open={attachmentToDelete !== null}
        title="Smazat přílohu"
        text="Opravdu chcete tuto přílohu smazat?"
        onConfirm={() => attachmentToDelete !== null && deleteMutation.mutate(attachmentToDelete)}
        onClose={() => setAttachmentToDelete(null)}
      />
    </Paper>
  );
}
