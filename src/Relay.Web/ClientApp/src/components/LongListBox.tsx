import { useCallback, useLayoutEffect, useRef, type ReactNode } from 'react';
import { Box, Typography } from '@mui/material';
import { useViewportFill } from '../hooks/useViewportFill';
import { LONG_LIST_AFTER, subordinatesCount } from '../lib/longList';

/** About twelve tree rows or table rows: enough to read a run of numbers, short of a screen. */
const BOX_HEIGHT = 12 * 56;

/**
 * Renders its children as they are when the list is short. When it is long, puts them in a box of
 * its own height with the count above it, and scrolls the box (not the page) to the row marked
 * `data-scroll-target` so the assignment being looked at is in view on arrival.
 */
export function LongListBox({
  count,
  label,
  indent = 0,
  showCount = true,
  fillRemaining = false,
  children,
}: {
  count: number;
  /** Names the scroll region for screen readers, e.g. "Sub-tasks: <name>". */
  label: string;
  /** Left offset of the count caption, to line up with the rows it heads. */
  indent?: number;
  /** Off where the heading above already gives the count. */
  showCount?: boolean;
  /**
   * The box reaches down to the bottom of the screen when there is more room there than its usual
   * twelve rows; what follows it is reached by
   * scrolling the page.
   */
  fillRemaining?: boolean;
  children: ReactNode;
}) {
  const boxRef = useRef<HTMLDivElement>(null);
  const long = count > LONG_LIST_AFTER;
  const fill = useViewportFill<HTMLDivElement>(fillRemaining && long, { minRem: 0, toScreenBottom: true });
  const usual = `min(${BOX_HEIGHT}px, 60vh)`;
  const fillRef = fill.ref;
  const setBox = useCallback(
    (node: HTMLDivElement | null) => {
      boxRef.current = node;
      fillRef(node);
    },
    [fillRef],
  );

  useLayoutEffect(() => {
    const box = boxRef.current;
    const target = box?.querySelector<HTMLElement>('[data-scroll-target="true"]');
    if (!box || !target) return;
    const offset = target.getBoundingClientRect().top - box.getBoundingClientRect().top;
    box.scrollTop += offset - box.clientHeight / 3;
  }, [long, count]);

  if (!long) return <>{children}</>;

  return (
    <Box>
      {showCount && (
        <Typography
          variant="caption"
          component="div"
          sx={{
            color: 'text.secondary',
            pl: `${indent}px`,
            py: 0.5,
            fontVariantNumeric: 'tabular-nums'
          }}>
          {subordinatesCount(count)}
        </Typography>
      )}
      <Box
        ref={setBox}
        role="region"
        aria-label={`${label} (${count})`}
        tabIndex={0}
        data-long-list="true"
        data-table-scroll="true"
        sx={{
          // On a phone a fixed twelve rows is nearly the whole screen: leave room to scroll the page.
          maxHeight: fill.room !== null ? `max(${fill.room}px, ${usual})` : usual,
          // Both ways: a wide table scrolls sideways here too, its header still sticking.
          overflow: 'auto',
          overscrollBehavior: 'contain',
          WebkitOverflowScrolling: 'touch',
          borderTop: 1,
          borderBottom: 1,
          borderColor: 'divider',
          '&:focus-visible': { outline: 2, outlineColor: (t) => t.app.data.focus, outlineOffset: -2 },
        }}
      >
        {children}
      </Box>
    </Box>
  );
}
