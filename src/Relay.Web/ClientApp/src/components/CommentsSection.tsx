import { useState } from 'react';
import DeleteOutlineIcon from '@mui/icons-material/DeleteOutlined';
import SendIcon from '@mui/icons-material/Send';
import {
  Alert,
  Box,
  Button,
  Divider,
  IconButton,
  Skeleton,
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
import { Surface } from './Surface';
import { UserAvatar } from './UserAvatar';
import { useCommentDraft } from '../hooks/useCommentDraft';
import { useProfilePhotoVersions } from '../hooks/useProfilePhoto';
import { formatDateTime } from '../lib/format';
import { isMac } from '../lib/platform';
import { isEmptyRichText, trimEmptyParagraphs } from '../lib/richText';
import { RichHtml } from './RichHtml';
import { useToast } from '../context/toast';
import { addedInformedMessage } from '../lib/mentions';

function errorMessage(error: unknown): string {
  if (error instanceof ApiError && error.status === 403) {
    return 'You can\'t comment on this task. Only the people on it and admins can comment.';
  }
  return 'Something went wrong. Please try again.';
}


/**
 * Comments with the editor on top. `plain` drops the card and uses a section label, for when the
 * section already sits inside a panel (the list's inspector).
 */
export function CommentsSection({ assignmentId, plain = false }: { assignmentId: number; plain?: boolean }) {
  const { data: user, isPending: userPending } = useUser();
  const queryClient = useQueryClient();
  const toast = useToast();
  const draft = useCommentDraft(user?.id ?? undefined, assignmentId);

  const [text, setText] = useState('<p></p>');
  // The editor reads `value` only when it mounts and the user loads asynchronously: it is not mounted until the draft of this person and task has been read into `text`. The
  // same step runs again when the inspector shows another task.
  const draftFor = `${user?.id ?? ''}:${assignmentId}`;
  const [loadedFor, setLoadedFor] = useState<string | null>(null);
  if (!userPending && loadedFor !== draftFor) {
    setLoadedFor(draftFor);
    setText(draft.read() ?? '<p></p>');
  }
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
      commentsApi.add({ assignmentId, text: trimEmptyParagraphs(text), authorGuid: user!.id! }, idempotencyKey),
    onSuccess: (response) => {
      draft.clear();
      setText('<p></p>');
      setIdempotencyKey(crypto.randomUUID());
      invalidate();
      // A mention added people as Informed: say who, and show them in People.
      const added = addedInformedMessage(response.addedInformed);
      if (added) {
        toast(added);
        void queryClient.invalidateQueries({ queryKey: ['assignments', 'detail', assignmentId] });
        void queryClient.invalidateQueries({ queryKey: ['changes', assignmentId] });
      }
    },
  });

  const deleteMutation = useMutation({
    mutationFn: (commentId: number) => commentsApi.remove(commentId, user!.id!),
    onSuccess: invalidate,
    onSettled: () => setCommentToDelete(null),
  });

  const isEmpty = isEmptyRichText(text);
  const canSubmit = !isEmpty && !addMutation.isPending && !!user?.id;

  // In the inspector (`plain`) the comments are part of the panel, not a card of their own.
  const body = (
    <>
      <Stack spacing={1} sx={{ mb: 2.5 }}>
        {loadedFor === draftFor ? (
          <RichTextEditor
            key={`${idempotencyKey}:${draftFor}`}
            value={text}
            onChange={(html) => {
              setText(html);
              draft.save(html);
            }}
            minRows={2}
            assignmentId={assignmentId}
            disabled={addMutation.isPending}
            onSubmit={() => canSubmit && addMutation.mutate()}
          />
        ) : (
          // The final size, so the page does not jump when the user arrives.
          <Skeleton variant="rounded" height={104} />
        )}
        {draft.saved && (
          <Typography variant="caption" sx={{
            color: 'text.secondary'
          }}>
            Draft saved
          </Typography>
        )}
        <Box sx={{ display: 'flex', justifyContent: 'flex-end' }}>
          {/* A disabled button does not fire mouse events, so the tooltip hangs on a span. */}
          <Tooltip title={isMac() ? 'Send (⌘↵)' : 'Send (Ctrl+Enter)'}>
            <span>
              <Button
                variant="contained"
                endIcon={<SendIcon />}
                disabled={!canSubmit}
                onClick={() => addMutation.mutate()}
              >
                Add comment
              </Button>
            </span>
          </Tooltip>
        </Box>
      </Stack>
      {(addMutation.isError || deleteMutation.isError) && (
        <Alert severity="error" sx={{ mb: 2 }}>
          {errorMessage(addMutation.error ?? deleteMutation.error)}
        </Alert>
      )}

      <QueryStateGate isPending={comments.isPending} error={comments.error}>
        {comments.data?.comments.length === 0 ? (
          <EmptyState compact message="No comments yet." />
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
                  <Stack direction="row" spacing={1} sx={{
                    alignItems: 'baseline'
                  }}>
                    <Typography variant="subtitle2">{comment.author.displayName}</Typography>
                    <Typography variant="caption" sx={{
                      color: 'text.secondary'
                    }}>
                      {formatDateTime(comment.dateCreated)}
                    </Typography>
                  </Stack>
                  <RichHtml html={comment.text} gap="0.4em" sx={{ fontSize: '0.875rem' }} />
                </Box>
                {user?.id === comment.author.guid && (
                  <Tooltip title="Delete comment">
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
        title="Delete comment"
        text="Delete this comment? This can't be undone."
        onConfirm={() => commentToDelete !== null && deleteMutation.mutate(commentToDelete)}
        onClose={() => setCommentToDelete(null)}
      />
    </>
  );

  return plain ? (
    <Box>
      <Typography variant="subtitle2" component="h3" sx={{ mb: 1.5 }}>
        Comments
      </Typography>
      {body}
    </Box>
  ) : (
    <Surface title="Comments">{body}</Surface>
  );
}
