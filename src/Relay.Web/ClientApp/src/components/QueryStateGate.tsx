import { useEffect, useState, type ReactNode } from 'react';
import { Alert, Box, keyframes, LinearProgress, useTheme } from '@mui/material';

// After transitions.dev "Skeleton loader and reveal": the placeholder and the content share one
// spot, and the one blurs out as the other blurs in.
const fadeOut = keyframes`
  to { opacity: 0; filter: blur(2px); }
`;
const fadeIn = keyframes`
  from { opacity: 0; filter: blur(2px); }
`;

/**
 * Pending/error wrapping around a query. `fallback` replaces the default progress bar when the
 * content has a known shape: a placeholder of the final size means the page does not jump when
 * the data arrives. With a fallback, the arrival is a cross-fade: placeholder and content sit in
 * one grid cell for a moment, the placeholder fading out over the content fading in. Content that
 * was already there when the gate mounted (from the cache) just appears.
 */
export function QueryStateGate({
  isPending,
  error,
  children,
  fallback,
}: {
  isPending: boolean;
  error: unknown;
  children: ReactNode;
  fallback?: ReactNode;
}) {
  // The placeholder still on screen after the data arrived, fading out; null once it is gone.
  const [leaving, setLeaving] = useState<ReactNode>(null);
  const [wasPending, setWasPending] = useState(isPending);
  if (wasPending !== isPending) {
    setWasPending(isPending);
    if (!isPending && fallback !== undefined && !error) setLeaving(fallback);
  }

  const theme = useTheme();
  const revealing = leaving !== null;
  useEffect(() => {
    if (!revealing) return;
    // A timer, not animationend: with Reduce Motion the animation is cut to nothing and the event
    // is not something to count on.
    const done = setTimeout(() => setLeaving(null), theme.app.motion.duration.reveal);
    return () => clearTimeout(done);
  }, [revealing, theme.app.motion.duration.reveal]);

  if (isPending) {
    return <>{fallback ?? <LinearProgress />}</>;
  }

  if (error) {
    return <Alert severity="error">Couldn't load the data. Please try again.</Alert>;
  }

  if (fallback === undefined) return <>{children}</>;

  // The same wrapper before, during and after the reveal, so the content is never remounted.
  return (
    <Box
      sx={(t) => {
        const reveal = `${t.app.motion.duration.reveal}ms ease-in-out both`;
        return {
          display: 'grid',
          gridTemplateColumns: 'minmax(0, 1fr)',
          // The height a card stretched by its grid gives the gate reaches the content: the
          // dashboard's overdue list fills the card with `height: 100%`, and without this it got
          // none and showed only the number above it.
          height: '100%',
          gridTemplateRows: 'minmax(0, 1fr)',
          '& > *': { gridArea: '1 / 1', minWidth: 0, minHeight: 0 },
          '& > .relay-reveal-out': { animation: `${fadeOut} ${reveal}`, pointerEvents: 'none', zIndex: 1 },
          '& > .relay-reveal-in': revealing ? { animation: `${fadeIn} ${reveal}` } : {},
        };
      }}
    >
      <Box className="relay-reveal-in relay-motion">{children}</Box>
      {revealing && (
        <Box className="relay-reveal-out relay-motion" aria-hidden>
          {leaving}
        </Box>
      )}
    </Box>
  );
}
