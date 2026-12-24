import { useRef, useState } from 'react';
import CheckBoxOutlineBlankRoundedIcon from '@mui/icons-material/CheckBoxOutlineBlankRounded';
import CheckBoxRoundedIcon from '@mui/icons-material/CheckBoxRounded';
import FileDownloadOutlinedIcon from '@mui/icons-material/FileDownloadOutlined';
import { Button, Divider, IconButton, ListItemIcon, ListItemText, Menu, MenuItem, Tooltip, Typography } from '@mui/material';
import { ExportFormat } from '../../api/contracts';
import { plural } from '../../lib/plural';

/**
 * "Export" for the whole current view. The menu says how many rows the file will hold, offers
 * Excel first (CSV second) and a switch for sub-assignments that stays open while you flip it.
 */
export function ExportMenu({
  count,
  onExport,
  pending,
  disabled = false,
  allowSubAssignments = true,
  iconOnly = false,
}: {
  count: number | undefined;
  onExport: (format: ExportFormat, includeSubAssignments: boolean) => void;
  pending: boolean;
  disabled?: boolean;
  /** Lists that already hold every level (personal, late) have nothing to add. */
  allowSubAssignments?: boolean;
  /** Just the symbol, named for a screen reader (the list header on a phone). */
  iconOnly?: boolean;
}) {
  const anchor = useRef<HTMLButtonElement>(null);
  const [open, setOpen] = useState(false);
  const [withSubs, setWithSubs] = useState(false);

  const run = (format: ExportFormat) => {
    setOpen(false);
    onExport(format, allowSubAssignments && withSubs);
  };

  const label = pending ? 'Exporting…' : 'Export';
  return (
    <>
      {iconOnly ? (
        <Tooltip title={label}>
          <span>
            <IconButton
              ref={anchor}
              onClick={() => setOpen(true)}
              disabled={disabled || pending}
              aria-label={label}
              aria-haspopup="menu"
              aria-expanded={open}
            >
              <FileDownloadOutlinedIcon />
            </IconButton>
          </span>
        </Tooltip>
      ) : (
        <Button
          ref={anchor}
          onClick={() => setOpen(true)}
          startIcon={<FileDownloadOutlinedIcon />}
          disabled={disabled || pending}
          color="inherit"
          aria-haspopup="menu"
          aria-expanded={open}
        >
          {label}
        </Button>
      )}
      <Menu
        anchorEl={anchor.current}
        open={open}
        onClose={() => setOpen(false)}
        anchorOrigin={{ vertical: 'bottom', horizontal: 'right' }}
        transformOrigin={{ vertical: 'top', horizontal: 'right' }}
        slotProps={{ list: { 'aria-label': 'Export' } }}
      >
        {count !== undefined && (
          <Typography
            variant="caption"
            component="div"
            sx={{
              color: 'text.secondary',
              px: 2,
              pt: 0.5,
              pb: 1
            }}>
            {count} {plural(count, ['task', 'tasks'])} in the current view
          </Typography>
        )}
        <MenuItem onClick={() => run(ExportFormat.Xlsx)}>
          <ListItemText primary="Excel (.xlsx)" />
        </MenuItem>
        <MenuItem onClick={() => run(ExportFormat.Csv)}>
          <ListItemText primary="CSV" />
        </MenuItem>
        {allowSubAssignments && <Divider />}
        {allowSubAssignments && (
        <MenuItem role="menuitemcheckbox" aria-checked={withSubs} onClick={() => setWithSubs((v) => !v)}>
          <ListItemIcon>
            {withSubs ? (
              <CheckBoxRoundedIcon fontSize="small" color="primary" />
            ) : (
              <CheckBoxOutlineBlankRoundedIcon fontSize="small" />
            )}
          </ListItemIcon>
          <ListItemText primary="Include sub-tasks" />
        </MenuItem>
        )}
      </Menu>
    </>
  );
}
