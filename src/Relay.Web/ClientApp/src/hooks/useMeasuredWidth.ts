import { useLayoutEffect, useState } from 'react';

/**
 * Reports the live pixel width of an element. Charts render at 1:1 instead of being
 * scaled by a viewBox, so strokes stay 2px and labels never stretch.
 */
export function useMeasuredWidth<T extends HTMLElement>(fallback = 640) {
  const [node, setNode] = useState<T | null>(null);
  const [width, setWidth] = useState(fallback);

  useLayoutEffect(() => {
    if (!node) return;

    setWidth(node.clientWidth || fallback);
    if (typeof ResizeObserver === 'undefined') return;

    const observer = new ResizeObserver(([entry]) => {
      const next = Math.round(entry.contentRect.width);
      if (next > 0) setWidth(next);
    });
    observer.observe(node);
    return () => observer.disconnect();
  }, [node, fallback]);

  return [setNode, width] as const;
}
