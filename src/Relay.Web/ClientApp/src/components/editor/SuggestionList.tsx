import type { ReactNode } from 'react';
import { Box, Paper, Typography } from '@mui/material';

/**
 * The list a trigger character opens in the editor:
 * ↑/↓ move, Enter or Tab inserts, Esc closes, a click inserts. With nothing to pick, Enter stays a new line.
 */
export function SuggestionMenu<T>({
  id,
  label,
  items,
  index,
  loading,
  hint,
  emptyText = 'Nothing found',
  keyOf,
  renderItem,
  onPick,
}: {
  id: string;
  label: string;
  items: T[];
  index: number;
  loading: boolean;
  /** Shown instead of the list before there is anything to search for. */
  hint?: string;
  emptyText?: string;
  keyOf: (item: T) => string;
  renderItem: (item: T, active: boolean) => ReactNode;
  onPick: (item: T) => void;
}) {
  const note = hint ?? (items.length === 0 ? (loading ? 'Searching…' : emptyText) : null);
  return (
    <Paper
      elevation={0}
      sx={(t) => ({
        width: '22rem',
        maxWidth: 'calc(100vw - 32px)',
        borderRadius: `${t.app.radius.control}px`,
        border: `1px solid ${t.app.elevation.hairline}`,
        boxShadow: t.app.elevation.overlay,
        overflow: 'hidden',
        py: 0.5,
      })}
    >
      {note !== null ? (
        <Typography
          variant="caption"
          component="div"
          sx={{
            color: 'text.secondary',
            px: 1.5,
            py: 1
          }}>
          {note}
        </Typography>
      ) : (
        <Box component="ul" role="listbox" id={id} aria-label={label} sx={{ listStyle: 'none', m: 0, p: 0 }}>
          {items.map((item, i) => (
            <Box
              component="li"
              key={keyOf(item)}
              id={`${id}-${i}`}
              role="option"
              aria-selected={i === index}
              // The editor keeps the focus and the caret; the click only picks.
              onMouseDown={(e) => e.preventDefault()}
              onClick={() => onPick(item)}
              sx={{
                px: 1.5,
                py: 0.75,
                cursor: 'pointer',
                bgcolor: i === index ? 'action.selected' : undefined,
                '&:hover': { bgcolor: i === index ? 'action.selected' : 'action.hover' },
              }}
            >
              {renderItem(item, i === index)}
            </Box>
          ))}
        </Box>
      )}
    </Paper>
  );
}
