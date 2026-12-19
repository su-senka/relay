import TaskAltRoundedIcon from '@mui/icons-material/TaskAltRounded';
import { Box } from '@mui/material';

/**
 * The app's mark: the one place the accent (ink) is spent as a solid fill. Used in the toolbar and
 * on the screens before it (sign-in, loading), so the brand is the same square everywhere. No
 * brand hue: every hue means a state.
 */
export function AppMark({ size = 28 }: { size?: number }) {
  return (
    <Box
      aria-hidden
      sx={{
        width: size,
        height: size,
        flexShrink: 0,
        display: 'flex',
        alignItems: 'center',
        justifyContent: 'center',
        borderRadius: `${Math.round((size * 20) / 28)}px`,
        bgcolor: 'primary.main',
        color: 'primary.contrastText',
        boxShadow: (t) => t.app.elevation.resting,
      }}
    >
      <TaskAltRoundedIcon sx={{ fontSize: Math.round((size * 17) / 28) }} />
    </Box>
  );
}
