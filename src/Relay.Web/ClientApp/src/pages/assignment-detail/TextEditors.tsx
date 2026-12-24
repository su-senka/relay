import { useState } from 'react';
import EditOutlinedIcon from '@mui/icons-material/EditOutlined';
import { Box, Button, IconButton, Stack, TextField, Tooltip, Typography } from '@mui/material';
import type { AssignmentDetail } from '../../api/contracts';
import { EmptyState } from '../../components/EmptyState';
import { RichHtml } from '../../components/RichHtml';
import { RichTextEditor } from '../../components/RichTextEditor';
import { useUnsavedChanges } from '../../hooks/useUnsavedChanges';
import { nameError } from '../assignment-form/formModel';
import { InlineEditor } from './EditableFact';
import type { useInlineEdit } from './inlineEdit';

type Edit = ReturnType<typeof useInlineEdit>;

/** The page title, renamed in place by whoever may edit the task. */
export function TitleEditor({ assignment: a, editable, edit }: { assignment: AssignmentDetail; editable: boolean; edit: Edit }) {
  const [editing, setEditing] = useState(false);
  const [draft, setDraft] = useState(a.name);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const title = (
    <Typography variant="h2" component="h1" sx={{ mt: 0.5, overflowWrap: 'anywhere' }}>
      {a.name}
      {editable && (
        <Tooltip title="Rename">
          <IconButton
            size="small"
            aria-label="Rename"
            onClick={() => {
              setDraft(a.name);
              setError(null);
              setEditing(true);
            }}
            sx={{ ml: 0.5, verticalAlign: 'middle', color: 'text.secondary' }}
          >
            <EditOutlinedIcon fontSize="small" />
          </IconButton>
        </Tooltip>
      )}
    </Typography>
  );
  if (!editing) return title;

  const save = async () => {
    const invalid = nameError(draft);
    if (invalid) return setError(invalid);
    if (draft.trim() === a.name.trim()) return setEditing(false);
    setSaving(true);
    const r = await edit.patch(
      { name: { from: a.name, to: draft.trim() } },
      { describe: { label: 'Name', mine: draft.trim(), theirs: (x) => x.name } },
    );
    setSaving(false);
    if (r === null) return;
    if (r.ok) setEditing(false);
    else setError(r.message);
  };

  return (
    <Box sx={{ mt: 0.5, maxWidth: '48rem' }}>
      <InlineEditor onSave={() => void save()} onCancel={() => setEditing(false)} saving={saving} error={error}>
        <TextField
          autoFocus
          fullWidth
          label="Name"
          value={draft}
          error={!!error}
          onChange={(e) => {
            setDraft(e.target.value);
            setError(null);
          }}
        />
      </InlineEditor>
    </Box>
  );
}

/**
 * Description: "Edit" opens the editor in place with Save / Cancel, no autosave.
 * Leaving the page with an unsaved text asks first.
 */
export function DescriptionBody({
  assignment: a,
  editing,
  onDone,
  edit,
}: {
  assignment: AssignmentDetail;
  editing: boolean;
  onDone: () => void;
  edit: Edit;
}) {
  if (!editing)
    return a.description ? (
      <RichHtml html={a.description} sx={{ typography: 'body1' }} />
    ) : (
      <EmptyState compact message="The task has no description." />
    );
  return <DescriptionEditor a={a} onDone={onDone} edit={edit} />;
}

function DescriptionEditor({ a, onDone, edit }: { a: AssignmentDetail; onDone: () => void; edit: Edit }) {
  const [draft, setDraft] = useState(a.description);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const guard = useUnsavedChanges(draft !== a.description && !saving);

  const save = async () => {
    if (draft === a.description) return onDone();
    setSaving(true);
    guard.allowLeave();
    const r = await edit.patch(
      { description: { from: a.description, to: draft } },
      {
        note: true,
        describe: {
          label: 'Description',
          mine: <RichHtml html={draft} />,
          theirs: (x) => (x.description ? <RichHtml html={x.description} /> : '–'),
        },
      },
    );
    setSaving(false);
    if (r?.ok) return onDone();
    guard.guardAgain();
    if (r) setError(r.message);
  };

  return (
    <Stack spacing={1.5}>
      {guard.dialog}
      <RichTextEditor label="Description" value={draft} onChange={setDraft} assignmentId={a.id} />
      {error && (
        <Typography variant="caption" role="alert" sx={{ color: (t) => t.app.data.danger }}>
          {error}
        </Typography>
      )}
      <Stack direction="row" spacing={1} sx={{
        justifyContent: 'flex-end'
      }}>
        <Button size="small" color="inherit" onClick={onDone} disabled={saving}>
          Cancel
        </Button>
        <Button size="small" variant="contained" onClick={() => void save()} disabled={saving}>
          {saving ? 'Saving…' : 'Save'}
        </Button>
      </Stack>
    </Stack>
  );
}
