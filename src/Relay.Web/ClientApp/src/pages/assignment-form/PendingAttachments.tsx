import { useRef, useState } from 'react';
import DeleteOutlineIcon from '@mui/icons-material/DeleteOutlined';
import UploadFileIcon from '@mui/icons-material/UploadFile';
import { Alert, Button, IconButton, List, ListItemIcon, ListItemText, Tooltip, Typography } from '@mui/material';
import { AnimatePresence } from 'motion/react';
import { FileDropZone } from '../../components/FileDropZone';
import { FileThumb, MotionListItem } from '../../components/FileRow';
import { arrive } from '../../lib/arrive';
import { Surface } from '../../components/Surface';
import { fileProblem, formatFileSize } from '../../lib/attachmentUpload';

const sameName = (a: File, b: File) => a.name.localeCompare(b.name, undefined, { sensitivity: 'accent' }) === 0;

/**
 * Files picked while creating a task. They upload once the task is saved (they need its id), so
 * here they are only listed. A file the API would refuse, or a second one of the same name, is
 * turned down at once and named. Files can be dropped on the card as well as picked.
 */
export function PendingAttachments({
  files,
  onChange,
  disabled,
}: {
  files: File[];
  onChange: (files: File[]) => void;
  disabled: boolean;
}) {
  const input = useRef<HTMLInputElement>(null);
  const [rejected, setRejected] = useState<string[]>([]);

  const add = (picked: File[]) => {
    const next = [...files];
    const turnedDown: string[] = [];
    for (const file of picked) {
      const problem = fileProblem(file) ?? (next.some((f) => sameName(f, file)) ? 'a file with the same name is already picked' : null);
      if (problem) turnedDown.push(`${file.name} (${problem})`);
      else next.push(file);
    }
    setRejected(turnedDown);
    onChange(next);
    if (input.current) input.current.value = '';
  };

  return (
    <FileDropZone onFiles={add} disabled={disabled} hint="They upload once the task is created.">
      <Surface
        title="Attachments"
        action={
          <Button size="small" variant="outlined" startIcon={<UploadFileIcon />} disabled={disabled} onClick={() => input.current?.click()}>
            Choose files
          </Button>
        }
      >
        <input ref={input} type="file" hidden multiple onChange={(e) => add(Array.from(e.target.files ?? []))} />

        {rejected.length > 0 && (
          <Alert severity="warning" sx={{ mb: 2 }} onClose={() => setRejected([])}>
            Not added: {rejected.join(', ')}.
          </Alert>
        )}

        {files.length === 0 ? (
          <Typography variant="body2" sx={{
            color: 'text.secondary'
          }}>
            The files upload right after the task is created.
          </Typography>
        ) : (
          <List dense disablePadding aria-label="Picked attachments">
            <AnimatePresence initial={false}>
              {files.map((file, index) => (
                // The button sits in the row's flow, as in AttachmentsSection: an absolutely placed one ran over long names.
                // Keyed by name: names are unique here, so a removed file folds away and the rest close up.
                <MotionListItem key={file.name} {...arrive(index)} divider={index < files.length - 1} sx={{ alignItems: 'flex-start' }}>
                  <ListItemIcon sx={{ minWidth: '2.25rem', mt: 1 }}>
                    <FileThumb file={file} />
                  </ListItemIcon>
                  <ListItemText
                    sx={{ flex: '1 1 auto', minWidth: 0, my: 0.5 }}
                    primary={file.name}
                    secondary={formatFileSize(file.size)}
                    slotProps={{ primary: { sx: { overflowWrap: 'anywhere' } } }}
                  />
                  <Tooltip title="Remove">
                    <IconButton
                      size="small"
                      aria-label={`Remove ${file.name}`}
                      disabled={disabled}
                      onClick={() => onChange(files.filter((f) => f !== file))}
                      sx={{ ml: 1, mt: 0.5, flexShrink: 0 }}
                    >
                      <DeleteOutlineIcon fontSize="small" />
                    </IconButton>
                  </Tooltip>
                </MotionListItem>
              ))}
            </AnimatePresence>
          </List>
        )}
      </Surface>
    </FileDropZone>
  );
}
