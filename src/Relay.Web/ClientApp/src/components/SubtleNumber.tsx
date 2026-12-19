import { useState } from 'react';
import { Box, keyframes } from '@mui/material';

// Transition after transitions.dev "Number subtle change": only the characters that changed
// cross-fade in place, rising when the figure grew and falling when it shrank. Distances are in em
// so they follow the figure's size.
const enter = keyframes`
  from {
    transform: translateY(calc(0.14em * var(--relay-figure-dir, 1)));
    opacity: 0;
    filter: blur(0.042em);
  }
`;
const leave = keyframes`
  to {
    transform: translateY(calc(-0.14em * var(--relay-figure-dir, 1)));
    opacity: 0;
    filter: blur(0.042em);
  }
`;

interface Change {
  text: string;
  previous: string | null;
  direction: 1 | -1;
  /** Bumps on every change, so the changed characters remount and their animation replays. */
  generation: number;
}

function direction(next: string, previous: string): 1 | -1 {
  const a = Number.parseFloat(next.replace(/\s/g, '').replace(',', '.'));
  const b = Number.parseFloat(previous.replace(/\s/g, '').replace(',', '.'));
  return Number.isFinite(a) && Number.isFinite(b) && a < b ? -1 : 1;
}

/**
 * A figure that changes quietly: on the first render it is plain text; when the value changes,
 * each character that differs swaps with a short cross-fade. A figure that gains or loses a digit
 * fades in whole, with nothing to cross from.
 */
export function SubtleNumber({ value }: { value: number | string }) {
  const text = String(value);
  const [change, setChange] = useState<Change>({ text, previous: null, direction: 1, generation: 0 });
  if (change.text !== text) {
    setChange({ text, previous: change.text, direction: direction(text, change.text), generation: change.generation + 1 });
  }

  if (change.previous === null) return <>{text}</>;

  const previous = change.previous;
  const sameLength = previous.length === text.length;
  return (
    <Box
      component="span"
      sx={(t) => ({
        display: 'inline-flex',
        alignItems: 'baseline',
        whiteSpace: 'pre',
        fontVariantNumeric: 'tabular-nums',
        '--relay-figure-dir': change.direction,
        '& .relay-figure-new': {
          display: 'inline-block',
          animation: `${enter} ${t.app.motion.duration.figure}ms ${t.app.motion.curve.settle} both`,
        },
        '& .relay-figure-old': {
          position: 'absolute',
          inset: 0,
          textAlign: 'center',
          pointerEvents: 'none',
          animation: `${leave} ${t.app.motion.duration.figure}ms ${t.app.motion.curve.settle} both`,
        },
      })}
    >
      {[...text].map((char, i) =>
        sameLength && previous[i] === char ? (
          char
        ) : (
          <Box component="span" key={`${change.generation}-${i}`} sx={{ position: 'relative', display: 'inline-block' }}>
            {sameLength && (
              <span className="relay-figure-old relay-motion" aria-hidden>
                {previous[i]}
              </span>
            )}
            <span className="relay-figure-new relay-motion">{char}</span>
          </Box>
        ),
      )}
    </Box>
  );
}
