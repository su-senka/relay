import { useRef, useState, type ReactNode } from 'react';
import { Box, Button, Stack, TextField, Typography } from '@mui/material';
import { useQuery, useQueryClient, type QueryKey } from '@tanstack/react-query';
import { assignmentsApi } from '../../api/clients/assignments';
import { departmentsApi } from '../../api/clients/departments';
import type { AssignmentDetail, InlineEditResponse, PatchAssignmentRequest } from '../../api/contracts';
import { ApiError } from '../../api/http';
import { useUser } from '../../auth/useUser';
import { ConfirmDialog } from '../../components/ConfirmDialog';
import { FormDialog } from '../../components/FormDialog';
import { useToast } from '../../context/toast';
import { addedInformedMessage } from '../../lib/mentions';

/** What a save came to: an editor stays open on a failure and shows its message. */
export type SaveResult = { ok: true } | { ok: false; message: string };

/** What a change sends back: the task as it is now. Only some changes add people as Informed. */
type EditResult = Pick<InlineEditResponse, 'detail' | 'rowVersion'> & Partial<Pick<InlineEditResponse, 'addedInformed'>>;

/** How the conflict dialog names a field and shows both values. */
export interface FieldDescription {
  label: string;
  /** The value being saved, as the editor shows it. */
  mine: ReactNode;
  /** The value now, from the task as it was just loaded. */
  theirs: (detail: AssignmentDetail) => ReactNode;
}

export interface PatchOptions {
  /** State, Start, Deadline, Progress and Description ask for a "Change note" first. */
  note?: boolean;
  /** Asked before anything else, e.g. a cancel that carries the open sub-tasks along. */
  confirm?: { title: string; text: string; confirmLabel: string };
  describe: FieldDescription;
}

const detailKey = (id: number): QueryKey => ['assignments', 'detail', id];

const isFieldConflict = (e: unknown): e is ApiError =>
  e instanceof ApiError && e.status === 409 && e.problem?.errorCode === 'ASSIGNMENT_FIELD_CONFLICT';

/** Words for a failed inline save. Validation messages are the server's own, written for people. */
export function inlineErrorMessage(e: unknown): string {
  if (e instanceof ApiError) {
    if (e.status === 400 || e.status === 422) return e.message;
    if (e.status === 403) return "You can't edit this task.";
    if (e.status === 409) return 'The task was just being changed. Please try again.';
  }
  return "Couldn't save the change. Please try again.";
}

/**
 * Inline editing of one task on its detail page. Every change goes
 * through here: one after another, so none starts from a version an earlier one has replaced;
 * each answer becomes the detail at once; a field someone else changed meanwhile asks whose value
 * stays. `dialogs` renders the note, the confirmation and the conflict.
 */
export function useInlineEdit(id: number) {
  const queryClient = useQueryClient();
  const toast = useToast();
  const queue = useRef<Promise<unknown>>(Promise.resolve());

  // A dialog keeps what it shows after it is answered (`open: false`), so it does not go blank
  // while it fades out.
  const [ask, setAsk] = useState<
    | { kind: 'confirm'; open: boolean; confirm: NonNullable<PatchOptions['confirm']>; resolve: (go: boolean) => void }
    | { kind: 'note'; open: boolean; resolve: (note: string | null | undefined) => void }
    | null
  >(null);
  const [note, setNote] = useState('');
  const [conflict, setConflict] = useState<{
    open: boolean;
    describe: FieldDescription;
    detail: AssignmentDetail;
    resolve: (overwrite: boolean) => void;
  } | null>(null);

  const apply = (response: EditResult) => {
    const added = addedInformedMessage(response.addedInformed);
    if (added) toast(added);
    queryClient.setQueryData<AssignmentDetail>(detailKey(id), { ...response.detail, rowVersion: response.rowVersion });
    // Lists, the parent (its progress), the history: everything else that shows this task.
    void queryClient.invalidateQueries({
      queryKey: ['assignments'],
      predicate: (q) => !(q.queryKey[1] === 'detail' && q.queryKey[2] === id),
    });
    void queryClient.invalidateQueries({ queryKey: ['changes', id] });
  };

  /** Runs after every change already sent for this task; a failure does not hold up the next. */
  const enqueue = <T,>(call: () => Promise<T>): Promise<T> => {
    const next = queue.current.catch(() => undefined).then(call);
    queue.current = next;
    return next;
  };

  /** A change with no note and no conflict to settle: people, tags, sections. */
  const call = async (send: () => Promise<EditResult>): Promise<SaveResult> => {
    try {
      apply(await enqueue(send));
      return { ok: true };
    } catch (e) {
      return { ok: false, message: inlineErrorMessage(e) };
    }
  };

  const askConfirm = (confirm: NonNullable<PatchOptions['confirm']>) =>
    new Promise<boolean>((resolve) => setAsk({ kind: 'confirm', open: true, confirm, resolve }));

  /** The note, `null` for "Save without note", `undefined` when the dialog was closed (no save). */
  const askNote = () =>
    new Promise<string | null | undefined>((resolve) => {
      setNote('');
      setAsk({ kind: 'note', open: true, resolve });
    });

  /**
   * Scalar fields, each `{ from, to }`. On a conflict the dialog shows the other value; "Overwrite
   * with mine" sends the change again from it.
   */
  const patch = async (request: PatchAssignmentRequest, options: PatchOptions): Promise<SaveResult | null> => {
    if (options.confirm && !(await askConfirm(options.confirm))) return null;
    let body = request;
    if (options.note) {
      const text = await askNote();
      if (text === undefined) return null;
      body = { ...request, note: text?.trim() || null };
    }

    for (;;) {
      try {
        apply(await enqueue(() => assignmentsApi.patch(id, body)));
        return { ok: true };
      } catch (e) {
        if (!isFieldConflict(e)) return { ok: false, message: inlineErrorMessage(e) };

        const fresh = await queryClient.fetchQuery({ queryKey: detailKey(id), queryFn: () => assignmentsApi.detail(id), staleTime: 0 });
        const overwrite = await new Promise<boolean>((resolve) =>
          setConflict({ open: true, describe: options.describe, detail: fresh, resolve }),
        );
        if (!overwrite) {
          toast('Kept the value someone else saved in the meantime.');
          return { ok: true };
        }
        // From what is there now: each conflicting field starts again from its current value.
        const current = e.problem?.current ?? {};
        const restarted: PatchAssignmentRequest = { ...body };
        for (const [field, value] of Object.entries(current)) {
          const change = restarted[field as keyof PatchAssignmentRequest];
          if (change && typeof change === 'object' && 'to' in change)
            (restarted as Record<string, unknown>)[field] = { from: value, to: change.to };
        }
        body = restarted;
      }
    }
  };

  const closeAsk = (value: boolean | string | null | undefined) => {
    if (!ask?.open) return;
    if (ask.kind === 'confirm') ask.resolve(value === true);
    else ask.resolve(value as string | null | undefined);
    setAsk({ ...ask, open: false });
  };
  const closeConflict = (overwrite: boolean) => {
    if (!conflict?.open) return;
    conflict.resolve(overwrite);
    setConflict({ ...conflict, open: false });
  };

  const dialogs = (
    <>
      <ConfirmDialog
        open={ask?.kind === 'confirm' && ask.open}
        title={ask?.kind === 'confirm' ? ask.confirm.title : ''}
        text={ask?.kind === 'confirm' ? ask.confirm.text : ''}
        confirmLabel={ask?.kind === 'confirm' ? ask.confirm.confirmLabel : ''}
        cancelLabel="Keep"
        onConfirm={() => closeAsk(true)}
        onClose={() => closeAsk(false)}
      />
      <FormDialog
        open={ask?.kind === 'note' && ask.open}
        title="Change note"
        submitLabel="Save"
        secondaryAction={<Button onClick={() => closeAsk(null)}>Save without note</Button>}
        onSubmit={() => closeAsk(note)}
        onClose={() => closeAsk(undefined)}
      >
        <TextField
          autoFocus
          fullWidth
          multiline
          minRows={2}
          label="Why the task changes (optional)"
          value={note}
          onChange={(e) => setNote(e.target.value)}
          helperText="It goes into the task's history."
        />
      </FormDialog>
      <FormDialog
        open={!!conflict?.open}
        title={conflict ? `${conflict.describe.label}: changed in the meantime` : ''}
        submitLabel="Overwrite with mine"
        secondaryAction={<Button onClick={() => closeConflict(false)}>Use theirs</Button>}
        onSubmit={() => closeConflict(true)}
        onClose={() => closeConflict(false)}
      >
        {conflict && (
          <Stack spacing={2}>
            <Typography variant="body2">Someone else changed this field before you saved.</Typography>
            {conflictValue('Saved now', conflict.describe.theirs(conflict.detail))}
            {conflictValue('Your change', conflict.describe.mine)}
          </Stack>
        )}
      </FormDialog>
    </>
  );

  return { patch, call, dialogs };
}

const conflictValue = (label: string, value: ReactNode) => (
  <Box>
    <Typography variant="caption" component="div" sx={{
      color: 'text.secondary'
    }}>
      {label}
    </Typography>
    <Typography variant="body2" component="div" sx={{ overflowWrap: 'anywhere' }}>
      {value}
    </Typography>
  </Box>
);

/**
 * Who may change the Responsible, as the server judges it: the Responsible, the creator, an admin of the
 * task's own department, an app admin.
 */
export function useResponsibleEditable(a: AssignmentDetail | undefined): boolean {
  const { data: user } = useUser();
  const same = (guid: string | undefined | null) => !!guid && !!user?.id && guid.toLowerCase() === user.id.toLowerCase();
  const personalRight = !!user?.isSuperAdmin || same(a?.owner?.guid) || same(a?.createdBy.guid);
  const departmentAdmin = useQuery({
    queryKey: ['departments', 'is-admin', a?.primaryDepartmentId, user?.id],
    queryFn: () => departmentsApi.isDepartmentAdmin(a!.primaryDepartmentId, user!.id!),
    enabled: !!a && !!user?.id && !personalRight,
    staleTime: 5 * 60_000,
  });
  return personalRight || departmentAdmin.data === true;
}
