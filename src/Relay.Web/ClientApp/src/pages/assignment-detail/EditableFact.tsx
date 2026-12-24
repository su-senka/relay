import { useState, type FormEvent, type ReactNode } from 'react';
import EditOutlinedIcon from '@mui/icons-material/EditOutlined';
import { Box, Button, ButtonBase, Stack, Typography } from '@mui/material';
import { visuallyHidden } from '../../lib/a11y';

export function Fact({ label, children }: { label: string; children: ReactNode }) {
  return (
    <Box>
      <Typography variant="caption" component="dt" sx={{
        color: 'text.secondary'
      }}>
        {label}
      </Typography>
      <Typography variant="body2" component="dd" sx={{ m: 0, overflowWrap: 'anywhere' }}>
        {children}
      </Typography>
    </Box>
  );
}

/**
 * A value that opens its editor where it stands: the value is the
 * button, a tint on hover and a pencil say so. Read-only without `editor`.
 */
export function EditableFact({
  label,
  children,
  editor,
}: {
  label: string;
  children: ReactNode;
  /** The editor in place of the value; `close` returns to the value. */
  editor?: (close: () => void) => ReactNode;
}) {
  const [editing, setEditing] = useState(false);
  if (!editor) return <Fact label={label}>{children}</Fact>;

  // While editing, the field's own label names it; a second one above it would crowd it.
  return (
    <Box>
      <Typography
        variant="caption"
        component="dt"
        sx={[{
          color: 'text.secondary'
        }, editing && visuallyHidden]}>
        {label}
      </Typography>
      <Box component="dd" sx={{ m: 0 }}>
        {editing ? editor(() => setEditing(false)) : <EditValue label={label} onClick={() => setEditing(true)}>{children}</EditValue>}
      </Box>
    </Box>
  );
}

/** The value as a button that opens its editor. */
export function EditValue({ label, onClick, children }: { label: string; onClick: () => void; children: ReactNode }) {
  return (
    <ButtonBase
      onClick={onClick}
      aria-label={`Edit: ${label}`}
      sx={{
        display: 'flex',
        width: 'calc(100% + 12px)',
        mx: '-6px',
        px: '6px',
        py: 0.25,
        gap: 1,
        justifyContent: 'space-between',
        alignItems: 'flex-start',
        textAlign: 'left',
        borderRadius: (t) => `${t.app.radius.control}px`,
        typography: 'body2',
        overflowWrap: 'anywhere',
        transition: (t) => `background-color 160ms ${t.app.easing}`,
        '& .edit-mark': { opacity: 0.55, transition: (t) => `opacity 160ms ${t.app.easing}` },
        '&:hover': { bgcolor: 'action.hover', '& .edit-mark': { opacity: 1 } },
        '&:focus-visible .edit-mark': { opacity: 1 },
      }}
    >
      <Box component="span" sx={{ minWidth: 0 }}>
        {children}
      </Box>
      <EditOutlinedIcon className="edit-mark" aria-hidden sx={{ fontSize: '1rem', mt: '0.15em', color: 'text.secondary', flexShrink: 0 }} />
    </ButtonBase>
  );
}

/**
 * The shell of an inline editor: Enter or Save saves, Esc or Cancel returns to the value. The
 * message of a refused save stays under the field until it is changed or saved again.
 */
export function InlineEditor({
  children,
  onSave,
  onCancel,
  saving,
  error,
  hideSave = false,
}: {
  children: ReactNode;
  onSave: () => void;
  onCancel: () => void;
  saving: boolean;
  error?: string | null;
  /** A pick list saves when picked: only Cancel is offered. */
  hideSave?: boolean;
}) {
  const submit = (e: FormEvent) => {
    e.preventDefault();
    if (!saving) onSave();
  };

  return (
    <Box
      component="form"
      onSubmit={submit}
      onKeyDown={(e) => {
        if (e.key === 'Escape' && !saving) {
          e.stopPropagation();
          onCancel();
        }
      }}
      sx={{ pt: 0.75 }}
    >
      <Stack spacing={1}>
        {children}
        {error && (
          <Typography variant="caption" role="alert" sx={{ color: (t) => t.app.data.danger }}>
            {error}
          </Typography>
        )}
        <Stack direction="row" spacing={1} sx={{
          justifyContent: 'flex-end'
        }}>
          <Button size="small" color="inherit" onClick={onCancel} disabled={saving}>
            Cancel
          </Button>
          {!hideSave && (
            <Button size="small" type="submit" variant="contained" disabled={saving}>
              {saving ? 'Saving…' : 'Save'}
            </Button>
          )}
        </Stack>
      </Stack>
    </Box>
  );
}
