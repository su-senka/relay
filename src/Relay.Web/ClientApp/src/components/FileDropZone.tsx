import { useEffect, useRef, useState, type DragEvent, type PointerEvent as ReactPointerEvent, type ReactNode } from 'react';
import UploadFileRoundedIcon from '@mui/icons-material/UploadFileRounded';
import { alpha, Box, Typography } from '@mui/material';
import { AnimatePresence, motion, useSpring } from 'motion/react';

const carriesFiles = (e: globalThis.DragEvent | DragEvent) => Array.from(e.dataTransfer?.types ?? []).includes('Files');

/** How far the zone leans toward the pointer, at most, in px. */
const LEAN = 6;
const spring = { stiffness: 320, damping: 22, mass: 0.6 };

/**
 * Lets files be dropped on a card. Nothing shows until files are dragged over the window; then the
 * card turns into a dashed drop zone that leans toward the pointer on a spring and firms up when
 * the files are over it. Dropped, it springs away into the card, where the caller lists the files
 * (after transitions.dev "Drag & drop with physics", written here; the original is a Pro recipe).
 *
 * Pointer only: the card's own button stays the way for the keyboard and for touch. While a zone is
 * on the page, a file dropped anywhere else is ignored rather than opened by the browser over the
 * app (which would leave the page and lose unsaved work).
 */
export function FileDropZone({
  onFiles,
  disabled = false,
  hint,
  children,
}: {
  onFiles: (files: File[]) => void;
  disabled?: boolean;
  /** Under "Drop files here": what happens to them. */
  hint: string;
  children: ReactNode;
}) {
  const [dragging, setDragging] = useState(false);
  const [over, setOver] = useState(false);
  const depth = useRef(0);
  const x = useSpring(0, spring);
  const y = useSpring(0, spring);
  const scale = useSpring(1, spring);

  useEffect(() => {
    if (disabled) return;
    const enter = (e: globalThis.DragEvent) => {
      if (!carriesFiles(e)) return;
      depth.current += 1;
      setDragging(true);
    };
    const leave = (e: globalThis.DragEvent) => {
      if (!carriesFiles(e)) return;
      depth.current = Math.max(0, depth.current - 1);
      if (depth.current === 0) setDragging(false);
    };
    // Without these the browser opens a file dropped beside the zone in place of the app.
    const allow = (e: globalThis.DragEvent) => {
      if (carriesFiles(e)) e.preventDefault();
    };
    const end = (e: globalThis.DragEvent) => {
      if (carriesFiles(e)) e.preventDefault();
      depth.current = 0;
      setDragging(false);
      setOver(false);
    };
    window.addEventListener('dragenter', enter);
    window.addEventListener('dragleave', leave);
    window.addEventListener('dragover', allow);
    window.addEventListener('drop', end);
    window.addEventListener('dragend', end);
    return () => {
      window.removeEventListener('dragenter', enter);
      window.removeEventListener('dragleave', leave);
      window.removeEventListener('dragover', allow);
      window.removeEventListener('drop', end);
      window.removeEventListener('dragend', end);
    };
  }, [disabled]);

  useEffect(() => {
    scale.set(over ? 1.015 : 1);
    if (!over) {
      x.set(0);
      y.set(0);
    }
  }, [over, scale, x, y]);

  const lean = (e: DragEvent<HTMLDivElement> | ReactPointerEvent<HTMLDivElement>) => {
    const box = e.currentTarget.getBoundingClientRect();
    const dx = (e.clientX - (box.left + box.width / 2)) / (box.width / 2);
    const dy = (e.clientY - (box.top + box.height / 2)) / (box.height / 2);
    x.set(Math.max(-1, Math.min(1, dx)) * LEAN);
    y.set(Math.max(-1, Math.min(1, dy)) * LEAN);
  };

  const drop = (e: DragEvent<HTMLDivElement>) => {
    e.preventDefault();
    e.stopPropagation();
    depth.current = 0;
    setDragging(false);
    setOver(false);
    const files = Array.from(e.dataTransfer.files);
    if (files.length > 0) onFiles(files);
  };

  return (
    <Box sx={{ position: 'relative' }}>
      {children}
      <AnimatePresence>
        {dragging && !disabled && (
          <Box
            component={motion.div}
            key="zone"
            initial={{ opacity: 0, scale: 0.97 }}
            animate={{ opacity: 1 }}
            // Dropped: it folds up into the top of the card, where the new rows land.
            exit={{ opacity: 0, scaleY: 0.3, transition: { type: 'spring', stiffness: 380, damping: 30 } }}
            style={{ x, y, scale, transformOrigin: 'top center' }}
            onDragEnter={(e: DragEvent<HTMLDivElement>) => {
              e.preventDefault();
              setOver(true);
            }}
            onDragOver={(e: DragEvent<HTMLDivElement>) => {
              e.preventDefault();
              e.dataTransfer.dropEffect = 'copy';
              lean(e);
            }}
            onDragLeave={(e: DragEvent<HTMLDivElement>) => {
              if (!e.currentTarget.contains(e.relatedTarget as Node | null)) setOver(false);
            }}
            onDrop={drop}
            sx={(t) => ({
              position: 'absolute',
              inset: 0,
              zIndex: 2,
              display: 'flex',
              flexDirection: 'column',
              alignItems: 'center',
              justifyContent: 'center',
              gap: 0.75,
              p: 2.5,
              textAlign: 'center',
              borderRadius: `${t.app.radius.card}px`,
              border: 2,
              borderStyle: over ? 'solid' : 'dashed',
              borderColor: over ? 'text.primary' : 'text.secondary',
              bgcolor: alpha(t.palette.background.paper, 0.96),
              boxShadow: over ? t.app.elevation.raised : t.app.elevation.resting,
              transition: `border-color .16s ${t.app.easing}, box-shadow .16s ${t.app.easing}`,
            })}
          >
            <Box
              component={motion.div}
              animate={{ y: over ? -4 : 0 }}
              transition={{ type: 'spring', stiffness: 500, damping: 18 }}
              sx={{ display: 'flex', color: over ? 'text.primary' : 'text.secondary', pointerEvents: 'none' }}
            >
              <UploadFileRoundedIcon fontSize="large" />
            </Box>
            <Typography variant="subtitle1" sx={{ pointerEvents: 'none' }}>
              Drop files here
            </Typography>
            <Typography
              variant="caption"
              sx={{
                color: 'text.secondary',
                pointerEvents: 'none'
              }}>
              {hint}
            </Typography>
          </Box>
        )}
      </AnimatePresence>
    </Box>
  );
}
