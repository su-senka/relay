import { CircularProgress, Stack } from '@mui/material';

/** Shown while a lazily loaded page's code arrives: a small spinner, announced as loading. */
export function RouteFallback() {
  return (
    <Stack
      role="status"
      aria-label="Loading"
      sx={{
        alignItems: 'center',
        justifyContent: 'center',
        minHeight: '40vh'
      }}>
      <CircularProgress size={20} />
    </Stack>
  );
}
