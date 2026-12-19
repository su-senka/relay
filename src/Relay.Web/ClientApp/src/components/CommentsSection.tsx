import { useState } from 'react';
import DeleteOutlineIcon from '@mui/icons-material/DeleteOutline';
import SendIcon from '@mui/icons-material/Send';
import {
  Alert,
  Box,
  Button,
  Divider,
  IconButton,
  Paper,
  Stack,
  Tooltip,
  Typography,
} from '@mui/material';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { commentsApi } from '../api/clients/comments';
import { ApiError } from '../api/http';
import { useUser } from '../auth/useUser';
import { ConfirmDialog } from './ConfirmDialog';
import { EmptyState } from './EmptyState';
import { QueryStateGate } from './QueryStateGate';
import { RichTextEditor } from './RichTextEditor';
import { UserAvatar } from './UserAvatar';
import { useProfilePhotoVersions } from '../hooks/useProfilePhoto';
import { formatDateTime } from '../lib/format';
import { safeHtml } from '../lib/sanitize';

function errorMessage(error: unknown): string {
  if (error instanceof ApiError && error.status === 403) {
    return 'Nemáte oprávnění komentovat tento úkol. Komentovat mohou pouze zúčastněné osoby a správci.';
  }
  return 'Operace se nezdařila. Zkuste to prosím znovu.';
}


export function CommentsSection({ assignmentId }: { assignmentId: number }) {
  const { data: user } = useUser();
  const queryClient = useQueryClient();

  const [text, setText] = useState('<p></p>');
  
  const [idempotencyKey, setIdempotencyKey] = useState(() => crypto.randomUUID());
  const [commentToDelete, setCommentToDelete] = useState<number | null>(null);

  const comments = useQuery({
    queryKey: ['comments', assignmentId],
    queryFn: () => commentsApi.forAssignment(assignmentId),
  });

  
  const photoVersions = useProfilePhotoVersions(
    comments.data?.comments.map((c) => c.author.guid) ?? [],
  );

  const invalidate = () => queryClient.invalidateQueries({ queryKey: ['comments', assignmentId] });

  const addMutation = useMutation({
    mutationFn: () =>
      commentsApi.add({ assignmentId, text: text.trim(), authorGuid: user!.id! }, idempotencyKey),
    onSuccess: () => {
      setText('<p></p>');
      setIdempotencyKey(crypto.randomUUID());
      invalidate();
    },
  });

  const deleteMutation = useMutation({
    mutationFn: (commentId: number) => commentsApi.remove(commentId, user!.id!),
    onSuccess: invalidate,
    onSettled: () => setCommentToDelete(null),
  });

  const isEmpty = text === '' || text === '<p></p>';
  const canSubmit = !isEmpty && !addMutation.isPending && !!user?.id;

  return (
    <Paper variant="outlined" sx={{ p: 2.5 }}>
      <Typography variant="subtitle1" sx={{ mb: 1.5 }}>
        Komentáře
      </Typography>

      <Stack spacing={1} sx={{ mb: 2.5 }}>
        <RichTextEditor
          key={idempotencyKey}
          value={text}
          onChange={setText}
          minRows={2}
          disabled={addMutation.isPending}
        />
        <Box sx={{ display: 'flex', justifyContent: 'flex-end' }}>
          <Button
            variant="contained"
            endIcon={<SendIcon />}
            disabled={!canSubmit}
            onClick={() => addMutation.mutate()}
          >
            Přidat komentář
          </Button>
        </Box>
      </Stack>
      {(addMutation.isError || deleteMutation.isError) && (
        <Alert severity="error" sx={{ mb: 2 }}>
          {errorMessage(addMutation.error ?? deleteMutation.error)}
        </Alert>
      )}

      <QueryStateGate isPending={comments.isPending} error={comments.error}>
        {comments.data?.comments.length === 0 ? (
          <EmptyState message="Zatím žádné komentáře." />
        ) : (
          <Stack spacing={2} divider={<Divider />}>
            {comments.data?.comments.map((comment) => (
              <Stack key={comment.id} direction="row" spacing={2}>
                <UserAvatar
                  guid={comment.author.guid}
                  name={comment.author.displayName}
                  version={photoVersions.data?.[comment.author.guid]}
                  size={36}
                />
                <Box sx={{ flexGrow: 1, minWidth: 0 }}>
                  <Stack direction="row" spacing={1} alignItems="baseline">
                    <Typography variant="subtitle2">{comment.author.displayName}</Typography>
                    <Typography variant="caption" color="text.secondary">
                      {formatDateTime(comment.dateCreated)}
                    </Typography>
                  </Stack>
                  <Box
                    component="div"
                    sx={{
                      fontSize: '0.875rem',
                      '& p': { margin: '0 0 0.4em' },
                      '& p:last-child': { marginBottom: 0 },
                      '& ul, & ol': { paddingLeft: '1.5em', margin: '0 0 0.4em' },
                      '& li p': { margin: 0 },
                    }}
                    dangerouslySetInnerHTML={{ __html: safeHtml(comment.text) }}
                  />
                </Box>
                {user?.id === comment.author.guid && (
                  <Tooltip title="Smazat komentář">
                    <IconButton
                      size="small"
                      onClick={() => setCommentToDelete(comment.id)}
                      disabled={deleteMutation.isPending}
                    >
                      <DeleteOutlineIcon fontSize="small" />
                    </IconButton>
                  </Tooltip>
                )}
              </Stack>
            ))}
          </Stack>
        )}
      </QueryStateGate>

      <ConfirmDialog
        open={commentToDelete !== null}
        title="Smazat komentář"
        text="Opravdu chcete tento komentář smazat? Akci nelze vrátit."
        onConfirm={() => commentToDelete !== null && deleteMutation.mutate(commentToDelete)}
        onClose={() => setCommentToDelete(null)}
      />
    </Paper>
  );
}
