import { Children, isValidElement, useLayoutEffect, useRef, type CSSProperties, type ReactNode } from 'react';
import { Box } from '@mui/material';

/** How far each card behind the first peeks out below it, and how many do. */
const PEEK = 8;
const PEEKING = 2;
/** Each card behind is this much narrower than the one in front. */
const SHRINK = 0.04;

/**
 * A short list folded into a deck: the first card in front, the next two peeking out below it.
 * Pointing at it, or tabbing into it, fans it out into the plain list with a spring; leaving folds
 * it back. Touch screens have no pointing, so there it is always the plain list; with Reduce
 * Motion the fold snaps instead of travelling. Children are the cards' contents; links inside
 * them stay ordinary links.
 *
 * The fold is measured, not guessed: every card is laid out in the list, and the folded position
 * is a transform from there, so cards of any height (a wrapped name, 200% text) line up.
 */
export function CardStack({ label, children }: { label: string; children: ReactNode }) {
  const items = Children.toArray(children);
  const keys = items.map((item, i) => (isValidElement(item) ? item.key : i)).join('|');
  const listRef = useRef<HTMLUListElement>(null);

  useLayoutEffect(() => {
    const list = listRef.current;
    if (!list) return;
    const measure = () => {
      const cards = [...list.children] as HTMLElement[];
      if (cards.length === 0) return;
      const front = cards[0];
      const frontBottom = front.offsetTop + front.offsetHeight;
      cards.forEach((card, i) => {
        const depth = Math.min(i, PEEKING);
        // Line each card's bottom up under the front card's, then let it peek `depth` steps lower.
        const y = frontBottom + depth * PEEK - (card.offsetTop + card.offsetHeight);
        card.style.setProperty('--relay-fold-y', `${y}px`);
        card.style.setProperty('--relay-fold-scale', String(1 - depth * SHRINK));
        card.style.setProperty('--relay-fold-opacity', i > PEEKING ? '0' : '1');
      });
      const last = cards[cards.length - 1];
      list.style.setProperty('--relay-height-folded', `${frontBottom + Math.min(cards.length - 1, PEEKING) * PEEK}px`);
      list.style.setProperty('--relay-height-open', `${last.offsetTop + last.offsetHeight}px`);
    };
    measure();
    if (typeof ResizeObserver === 'undefined') return;
    const observer = new ResizeObserver(measure);
    [...list.children].forEach((card) => observer.observe(card));
    return () => observer.disconnect();
  }, [keys]);

  return (
    <Box
      ref={listRef}
      component="ul"
      aria-label={label}
      sx={(t) => {
        const { curve, duration } = t.app.motion;
        const travel = `${duration.stack}ms ${curve.spring}`;
        return {
          m: 0,
          p: 0,
          listStyle: 'none',
          display: 'flex',
          flexDirection: 'column',
          gap: 1,
          position: 'relative',
          '& > li': {
            position: 'relative',
            // The folded list is shorter than its cards; they must keep their own height.
            flexShrink: 0,
            px: 1.5,
            py: 1.25,
            borderRadius: `${t.app.radius.control}px`,
            border: 1,
            borderColor: 'divider',
            bgcolor: 'background.paper',
            boxShadow: t.app.elevation.resting,
            transformOrigin: 'bottom center',
          },
          // Folded only where a pointer can unfold it, and only with more than one card.
          '@media (hover: hover) and (pointer: fine)': items.length < 2 ? {} : {
            height: 'var(--relay-height-folded, auto)',
            transition: `height ${travel}`,
            '& > li': {
              transform: 'translateY(var(--relay-fold-y, 0)) scale(var(--relay-fold-scale, 1))',
              opacity: 'var(--relay-fold-opacity, 1)',
              transition: `transform ${travel} calc(var(--relay-depth) * 20ms), opacity ${duration.stack / 2}ms ${curve.settle}`,
            },
            '&:hover, &:focus-within': {
              height: 'var(--relay-height-open, auto)',
              '& > li': { transform: 'none', opacity: 1 },
            },
          },
        };
      }}
    >
      {items.map((item, i) => (
        <li key={isValidElement(item) ? item.key : i} style={{ zIndex: items.length - i, '--relay-depth': i } as CSSProperties}>
          {item}
        </li>
      ))}
    </Box>
  );
}
