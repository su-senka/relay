import { useCallback, useRef } from 'react';
import { keyframes, type SxProps, type Theme } from '@mui/material';

// After transitions.dev "Error state shake": right, left, a smaller right, rest. Each leg eases on
// its own; the stops are the legs' cumulative share of the whole (80, 80, 60, 60 of 280ms).
const shakeFrames = keyframes`
  0% { transform: translateX(0); animation-timing-function: var(--relay-shake-ease); }
  28.57% { transform: translateX(6px); animation-timing-function: var(--relay-shake-ease); }
  57.14% { transform: translateX(-6px); animation-timing-function: var(--relay-shake-ease); }
  78.57% { transform: translateX(4px); animation-timing-function: var(--relay-shake-ease); }
  100% { transform: translateX(0); }
`;

/**
 * A short sideways shake for the control that was just refused (Save with fields still wrong).
 * Decoration only: the refusal is said in words next to it. Spread `sx` onto the element, give it
 * `ref`, and call `shake()`; calling it again mid-shake starts over.
 */
export function useShake<T extends HTMLElement>() {
  const ref = useRef<T>(null);

  const shake = useCallback(() => {
    const el = ref.current;
    if (!el) return;
    el.classList.remove('relay-shaking');
    void el.offsetWidth; // restart the animation
    el.classList.add('relay-shaking');
  }, []);

  const sx: SxProps<Theme> = (t) => ({
    '--relay-shake-ease': t.app.motion.curve.settle,
    '&.relay-shaking': { animation: `${shakeFrames} ${t.app.motion.duration.shake}ms linear` },
  });

  return { ref, shake, sx, onAnimationEnd: () => ref.current?.classList.remove('relay-shaking') };
}
