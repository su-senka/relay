import { useEffect, useState } from 'react';
import InsertDriveFileOutlinedIcon from '@mui/icons-material/InsertDriveFileOutlined';
import { Box, ListItem } from '@mui/material';
import { motion } from 'motion/react';

/** A list row that can spring in and fold away: `<MotionListItem {...arrive(i)}>` (lib/arrive) inside `<AnimatePresence>`. */
export const MotionListItem = motion.create(ListItem);

/**
 * The file's mark in a list: a small thumbnail for an image picked from this computer, otherwise
 * the file icon. The image is read locally (an object URL), never sent anywhere to be shown.
 */
export function FileThumb({ file }: { file?: File }) {
  const [url, setUrl] = useState<string | null>(null);
  const isImage = file?.type.startsWith('image/') ?? false;

  useEffect(() => {
    if (!file || !isImage) return;
    const next = URL.createObjectURL(file);
    setUrl(next);
    return () => URL.revokeObjectURL(next);
  }, [file, isImage]);

  if (isImage && url) {
    return (
      <Box
        component="img"
        src={url}
        alt=""
        sx={{ width: '1.75rem', height: '1.75rem', objectFit: 'cover', borderRadius: '6px', border: 1, borderColor: 'divider', display: 'block' }}
      />
    );
  }
  return <InsertDriveFileOutlinedIcon fontSize="small" />;
}
