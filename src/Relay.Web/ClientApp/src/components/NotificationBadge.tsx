import { useState, type ReactNode } from 'react';
import { Box, keyframes } from '@mui/material';

// Transition after transitions.dev "Notification badge": the badge slides in on a diagonal while
// its dot pops with a small overshoot; the icon it sits on never moves.
const slideIn = keyframes`
  from { transform: translate(-0.5rem, 0.75rem); }
  to { transform: translate(0, 0); }
`;

/**
 * A count on the corner of an icon. It arrives sliding in and popping, and leaves shrinking and
 * blurring away, still showing the last count while it goes. Hidden from assistive technology:
 * the button it sits in names the count ("Notifications, 3 unread").
 */
export function NotificationBadge({ count, max = 99, children }: { count: number; max?: number; children: ReactNode }) {
  const open = count > 0;
  // The count it showed last, kept while the badge closes so it doesn't shrink away empty.
  const [shown, setShown] = useState(count);
  if (open && count !== shown) setShown(count);

  return (
    <Box component="span" sx={{ position: 'relative', display: 'inline-flex', verticalAlign: 'middle' }}>
      {children}
      <Box
        component="span"
        aria-hidden
        sx={{ position: 'absolute', top: 0, right: 0, transform: 'translate(50%, -50%)', pointerEvents: 'none' }}
      >
        <Box
          component="span"
          className="relay-motion"
          data-open={open}
          sx={(t) => ({
            display: 'block',
            animation: open ? `${slideIn} ${t.app.motion.duration.badgeSlide}ms ${t.app.motion.curve.settle}` : 'none',
          })}
        >
          <Box
            component="span"
            sx={(t) => {
              const { curve, duration } = t.app.motion;
              return {
                display: 'flex',
                alignItems: 'center',
                justifyContent: 'center',
                minWidth: '1.25rem',
                height: '1.25rem',
                px: 0.75,
                borderRadius: `${t.app.radius.pill}px`,
                bgcolor: 'error.main',
                color: 'error.contrastText',
                typography: 'caption',
                fontWeight: 500,
                fontVariantNumeric: 'tabular-nums',
                transform: open ? 'scale(1)' : 'scale(0)',
                opacity: open ? 1 : 0,
                filter: open ? 'blur(0)' : 'blur(2px)',
                transition: open
                  ? `transform ${duration.badgePop}ms ${curve.pop}, opacity ${duration.badgeFade}ms ${curve.pop}, filter ${duration.badgePop}ms ${curve.pop}`
                  : `transform ${duration.badgeExit}ms ${curve.exit}, opacity ${duration.badgeExit}ms ${curve.exit}, filter ${duration.badgeExit}ms ${curve.exit}`,
              };
            }}
          >
            {shown > max ? `${max}+` : shown}
          </Box>
        </Box>
      </Box>
    </Box>
  );
}
