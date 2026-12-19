import { useState, type CSSProperties } from 'react';
import PushPinOutlinedIcon from '@mui/icons-material/PushPinOutlined';
import PushPinRoundedIcon from '@mui/icons-material/PushPinRounded';
import { Box, IconButton, keyframes, Tooltip, useTheme, type SxProps, type Theme } from '@mui/material';

// Transition after transitions.dev "Like button", in ink: the pin fills, pops with an overshoot,
// and eight specks spray outward. Unpinning only empties it: the celebration plays one way.
const pop = keyframes`
  0% { transform: scale(1); }
  30% { transform: scale(0.82); }
  100% { transform: scale(1); }
`;
const burst = keyframes`
  0% { opacity: 0; transform: translate(0, 0) scale(0.4); }
  20% { opacity: 1; transform: translate(calc(var(--px) * 0.25), calc(var(--py) * 0.25)) scale(1); }
  100% { opacity: 0; transform: translate(var(--px), var(--py)) scale(var(--end-scale)); }
`;

interface Speck {
  x: number;
  y: number;
  size: number;
  duration: number;
  delay: number;
  endScale: number;
}

const SPECKS = 8;

/** Eight specks around the circle, each a little off its slot so the spray looks thrown. */
function spray(baseDuration: number): Speck[] {
  return Array.from({ length: SPECKS }, (_, i) => {
    const angle = (i / SPECKS) * Math.PI * 2 + (Math.random() - 0.5) * 0.5;
    const distance = 20 * (0.8 + Math.random() * 0.4);
    return {
      x: Math.cos(angle) * distance,
      y: Math.sin(angle) * distance,
      size: 2.5 * (0.8 + Math.random() * 0.5),
      duration: baseDuration * (0.85 + Math.random() * 0.3),
      delay: Math.random() * 40,
      endScale: 0.4 + Math.random() * 0.4,
    };
  });
}

/**
 * Pin / Unpin as a toggle button: the outline pin when off, the filled pin in ink when on.
 * Pinning fills and pops it with a spray of specks; that is all decoration, the state is in
 * `aria-pressed` and the label.
 */
export function PinToggle({ pinned, onToggle, sx }: { pinned: boolean; onToggle: () => void; sx?: SxProps<Theme> }) {
  // Bumps on each pin, so the pop and the spray remount and replay; 0 = never pinned here, no burst.
  const [burstKey, setBurstKey] = useState(0);
  const [specks, setSpecks] = useState<Speck[]>([]);
  const theme = useTheme();
  const label = pinned ? 'Unpin' : 'Pin';

  const toggle = () => {
    if (!pinned) {
      setSpecks(spray(theme.app.motion.duration.particles));
      setBurstKey((k) => k + 1);
    }
    onToggle();
  };

  return (
    <Tooltip title={label}>
      <IconButton
        size="small"
        aria-label={label}
        aria-pressed={pinned}
        onClick={toggle}
        sx={[
          (t) => ({
            color: pinned ? 'text.primary' : 'text.secondary',
            transition: `color ${t.app.motion.duration.pinFill}ms ${t.app.motion.curve.settle}`,
          }),
          ...(Array.isArray(sx) ? sx : [sx]),
        ]}
      >
        {/* The pop lives on a wrapper, not the <svg>: a transformed inline SVG is rasterised at 1x in Chromium. */}
        <Box
          component="span"
          key={burstKey}
          className="relay-motion"
          sx={(t) => ({
            position: 'relative',
            display: 'inline-flex',
            animation: burstKey > 0 && pinned ? `${pop} ${t.app.motion.duration.pinPop}ms ${t.app.motion.curve.popStrong}` : 'none',
            '& svg': { transition: `opacity ${t.app.motion.duration.pinFill}ms ${t.app.motion.curve.settle}` },
          })}
        >
          <PushPinOutlinedIcon fontSize="small" sx={{ opacity: pinned ? 0 : 1 }} />
          <PushPinRoundedIcon fontSize="small" sx={{ position: 'absolute', inset: 0, opacity: pinned ? 1 : 0 }} />
        </Box>
        {burstKey > 0 && pinned && (
          <Box
            component="span"
            key={`burst-${burstKey}`}
            aria-hidden
            sx={{ position: 'absolute', left: '50%', top: '50%', width: 0, height: 0, pointerEvents: 'none' }}
          >
            {specks.map((s, i) => (
              <Box
                key={i}
                component="i"
                className="relay-motion"
                style={
                  {
                    '--px': `${s.x}px`,
                    '--py': `${s.y}px`,
                    '--end-scale': s.endScale,
                    width: s.size,
                    height: s.size,
                    left: -s.size / 2,
                    top: -s.size / 2,
                    animationDuration: `${s.duration}ms`,
                    animationDelay: `${s.delay}ms`,
                  } as CSSProperties
                }
                sx={{
                  position: 'absolute',
                  borderRadius: '50%',
                  bgcolor: 'currentColor',
                  opacity: 0,
                  animationName: `${burst}`,
                  animationTimingFunction: 'ease-out',
                  animationFillMode: 'forwards',
                }}
              />
            ))}
          </Box>
        )}
      </IconButton>
    </Tooltip>
  );
}
