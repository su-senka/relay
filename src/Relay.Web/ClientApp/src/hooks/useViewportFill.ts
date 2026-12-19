import { useCallback, useLayoutEffect, useState } from 'react';
import { useMediaQuery } from '@mui/material';

/** Marks the box the page renders into (`AppLayout`): the end of the page is the end of this box. */
export const PAGE_CONTENT_ATTR = 'data-page-content';

const px = (value: string) => parseFloat(value) || 0;

/**
 * The room from `el`'s top to the bottom of the window, less what the page keeps below it: the
 * bottom padding, border and margin of `el` and each box around it up to the page, and the shell's
 * own bottom padding. None of that depends on `el`'s height, so giving `el` this as its max height
 * never feeds back into the next measurement. With `toScreenBottom` only the shell's padding counts
 * (content after `el` is reached by scrolling the page).
 */
function roomBelowTop(el: HTMLElement, toScreenBottom: boolean): number | null {
  const page = el.closest<HTMLElement>(`[${PAGE_CONTENT_ATTR}]`);
  if (!page) return null;

  let below = page.parentElement ? px(getComputedStyle(page.parentElement).paddingBottom) : 0;
  if (!toScreenBottom) {
    for (let node: HTMLElement | null = el; node && node !== page.parentElement; node = node.parentElement) {
      const style = getComputedStyle(node);
      below += px(style.marginBottom);
      if (node !== el) below += px(style.paddingBottom) + px(style.borderBottomWidth);
    }
  }

  const top = el.getBoundingClientRect().top + window.scrollY;
  return Math.floor(window.innerHeight - top - below);
}

/**
 * A scroll box that ends where the window ends, so a list page itself does not scroll. Attach `ref` to the box and use `room` (px) as its max height; `room` is null
 * when the box can't be measured or the room is under `minRem` (a phone, 200 % text), and the
 * caller then keeps the box as it was, the page scrolling. Below 600px (a phone) it is always null:
 * there the window grows and shrinks with the address bar as the page scrolls, and a box inside a
 * page is awkward to scroll by touch.
 *
 * Measured again whenever anything on the page changes size (a filter token wraps, rows load) and
 * when the window does.
 */
export function useViewportFill<T extends HTMLElement>(
  enabled: boolean,
  { minRem = 20, toScreenBottom = false }: { minRem?: number; toScreenBottom?: boolean } = {},
) {
  const [el, setEl] = useState<T | null>(null);
  const [room, setRoom] = useState<number | null>(null);
  const ref = useCallback((node: T | null) => setEl(node), []);
  const wide = useMediaQuery('(min-width:37.5em)', { noSsr: true });
  const active = enabled && wide;

  useLayoutEffect(() => {
    if (!active || !el) {
      setRoom(null);
      return;
    }
    const measure = () => {
      const available = roomBelowTop(el, toScreenBottom);
      const rem = px(getComputedStyle(document.documentElement).fontSize) || 16;
      setRoom(available !== null && available >= minRem * rem ? available : null);
    };
    measure();

    window.addEventListener('resize', measure);
    const page = el.closest(`[${PAGE_CONTENT_ATTR}]`);
    const observer = page && typeof ResizeObserver !== 'undefined' ? new ResizeObserver(measure) : null;
    if (page) observer?.observe(page);
    return () => {
      window.removeEventListener('resize', measure);
      observer?.disconnect();
    };
  }, [el, active, minRem, toScreenBottom]);

  return { ref, room };
}
