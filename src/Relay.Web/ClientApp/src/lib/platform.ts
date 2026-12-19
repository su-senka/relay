/**
 * True on macOS (and iPadOS/iOS), where the shortcut modifier is ⌘ and not Ctrl. `userAgentData`
 * is not in every browser (Safari, Firefox), so it falls back to the older `navigator.platform`.
 * Only for labels: key handling uses Tiptap's `Mod`, which already picks the right key.
 */
export function isMac(): boolean {
  if (typeof navigator === 'undefined') return false;
  const platform = (navigator as Navigator & { userAgentData?: { platform?: string } }).userAgentData?.platform ?? navigator.platform;
  return /mac|iphone|ipad|ipod/i.test(platform ?? '');
}
