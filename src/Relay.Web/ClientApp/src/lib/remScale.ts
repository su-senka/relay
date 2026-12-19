/** The root font size against the default 16px: 2 at 200% browser text. Charts scale their padding by it. */
export function remScale() {
  if (typeof window === 'undefined') return 1;
  const px = parseFloat(window.getComputedStyle(document.documentElement).fontSize);
  return Number.isFinite(px) && px > 0 ? px / 16 : 1;
}
