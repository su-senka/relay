import { useCallback, useLayoutEffect, useRef, type ReactNode } from 'react';
import { Box, keyframes } from '@mui/material';
import { motion } from '../theme/tokens';

const { offset, scale, opacity, fade } = motion.feed;

// A row coming in at the bottom edge rises into place; one leaving at the top sinks away.
const rise = keyframes`
  from { opacity: ${opacity}; transform: translateY(${offset}px) scale(${scale}); }
`;
const sink = keyframes`
  to { opacity: ${opacity}; transform: translateY(-${offset}px) scale(${scale}); }
`;
// Reduce Motion: the rows only fade, they do not travel.
const fadeIn = keyframes`
  from { opacity: ${opacity}; }
`;
const fadeOut = keyframes`
  to { opacity: ${opacity}; }
`;

/**
 * A list that scrolls inside its card instead of making the page long: a vertical carousel of
 * rows. When a scroll stops near a row edge it rests there (proximity snap). A row
 * entering at the bottom rises in out of a slight fade and scale; one leaving at the top sinks
 * away. An edge with more rows beyond it fades out, so a cut row reads as "more this way".
 *
 * The rows follow the scroll itself (CSS scroll-driven animations, `animation-timeline: view()`),
 * so no script runs while scrolling. A browser without them (Firefox today) gets a plain scroll
 * box with the edge fades. With Reduce Motion the rows only fade. Only direct `li` children
 * move; a `div` feed (a `CardStack` inside, which moves its own cards) gets the box and the fades.
 *
 * Height: `maxHeight` caps it, or `fill` makes it take the rest of a card that has a height (a
 * `Surface` with `scroll`). Rows are the caller's; links inside them stay ordinary links.
 */
export function ScrollFeed({
  label,
  children,
  component = 'ul',
  maxHeight,
  fill = false,
  sx,
}: {
  /** Names the list (or the box, for a `div` feed) for a screen reader. */
  label: string;
  children: ReactNode;
  component?: 'ul' | 'div';
  maxHeight?: string | Record<string, string>;
  fill?: boolean;
  sx?: object;
}) {
  const ref = useRef<HTMLElement>(null);

  // Which edges have rows beyond them, as attributes the fades key off: written straight to the
  // element, so scrolling never re-renders the rows.
  const mark = useCallback(() => {
    const el = ref.current;
    if (!el) return;
    el.toggleAttribute('data-more-above', el.scrollTop > 1);
    el.toggleAttribute('data-more-below', el.scrollTop + el.clientHeight < el.scrollHeight - 1);
  }, []);

  useLayoutEffect(() => {
    const el = ref.current;
    if (!el) return;
    mark();
    if (typeof ResizeObserver === 'undefined') return;
    // The box resizes with the window; its content when rows load or a row wraps.
    const observer = new ResizeObserver(mark);
    observer.observe(el);
    [...el.children].forEach((child) => observer.observe(child));
    return () => observer.disconnect();
  });

  return (
    <Box
      ref={ref}
      component={component}
      aria-label={label}
      role={component === 'div' ? 'region' : undefined}
      onScroll={mark}
      sx={[
        {
          m: 0,
          p: 0,
          listStyle: 'none',
          overflowY: 'auto',
          overflowX: 'hidden',
          scrollSnapType: 'y proximity',
          '& > li': { scrollSnapAlign: 'start' },
          // The fades: a mask over the box, opaque except a strip at each edge that has more beyond it.
          '--relay-fade-top': '0px',
          '--relay-fade-bottom': '0px',
          '&[data-more-above]': { '--relay-fade-top': `${fade}px` },
          '&[data-more-below]': { '--relay-fade-bottom': `${fade}px` },
          maskImage:
            'linear-gradient(to bottom, transparent, #000 var(--relay-fade-top), #000 calc(100% - var(--relay-fade-bottom)), transparent)',
          '@supports (animation-timeline: view())': {
            '& > li': {
              animation: `${rise} linear both, ${sink} linear both`,
              animationTimeline: 'view(), view()',
              animationRange: 'entry 0% entry 100%, exit 0% exit 100%',
            },
            '@media (prefers-reduced-motion: reduce)': {
              '& > li': { animationName: `${fadeIn}, ${fadeOut}` },
            },
          },
          ...(maxHeight !== undefined && { maxHeight }),
          ...(fill && { flex: 1, minHeight: 0 }),
        },
        sx ?? {},
      ]}
    >
      {children}
    </Box>
  );
}
