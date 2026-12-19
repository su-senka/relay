import DeleteIcon from '@mui/icons-material/Delete';
import DownloadIcon from '@mui/icons-material/Download';
import { Box, Button, Paper, Typography } from '@mui/material';

function recordsLabel(count: number) {
  if (count === 1) return 'záznam';
  if (count >= 2 && count <= 4) return 'záznamy';
  return 'záznamů';
}


export function BulkActionBar({
  count,
  onExport,
  onDelete,
  onCancel,
  deleting,
}: {
  count: number;
  onExport: () => void;
  onDelete: () => void;
  onCancel: () => void;
  deleting?: boolean;
}) {
  if (count === 0) return null;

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
      <Typography variant="body2" fontWeight={500}>
        Vybráno {count} {recordsLabel(count)}
      </Typography>
      <Box sx={{ flexGrow: 1 }} />
      <Button size="small" startIcon={<DownloadIcon />} onClick={onExport} disabled={deleting}>
        Export
      </Button>
      <Button size="small" color="error" startIcon={<DeleteIcon />} onClick={onDelete} disabled={deleting}>
        Smazat
      </Button>
      <Button size="small" onClick={onCancel} disabled={deleting}>
        Zrušit
      </Button>
    </Paper>
  );
}
