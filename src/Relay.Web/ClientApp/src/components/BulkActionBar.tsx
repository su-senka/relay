import DeleteIcon from '@mui/icons-material/Delete';
import DownloadIcon from '@mui/icons-material/Download';
import { Box, Button, Paper, Typography } from '@mui/material';
import { plural } from '../lib/plural';

export function BulkActionBar({
  count,
  onExport,
  onDelete,
  onCancel,
  deleting,
  open,
  cancelLabel = 'Cancel',
}: {
  count: number;
  onExport: () => void;
  onDelete: () => void;
  onCancel: () => void;
  deleting?: boolean;
  /** Keep the bar up with nothing ticked yet (an explicit selection mode). Default: only while something is. */
  open?: boolean;
  cancelLabel?: string;
}) {
  if (!(open ?? count > 0)) return null;

  return (
    <Paper
      variant="outlined"
      sx={{
        display: 'flex',
        alignItems: 'center',
        gap: 2,
        px: 2,
        py: 1,
        mb: 1,
        bgcolor: 'action.selected',
      }}
    >
      <Typography variant="body2" sx={{
        fontWeight: 500
      }}>
        {count} {plural(count, ['item', 'items'])} selected
      </Typography>
      <Box sx={{ flexGrow: 1 }} />
      <Button size="small" startIcon={<DownloadIcon />} onClick={onExport} disabled={deleting || count === 0}>
        Export selected
      </Button>
      <Button size="small" color="error" startIcon={<DeleteIcon />} onClick={onDelete} disabled={deleting || count === 0}>
        Delete
      </Button>
      <Button size="small" onClick={onCancel} disabled={deleting}>
        {cancelLabel}
      </Button>
    </Paper>
  );
}
