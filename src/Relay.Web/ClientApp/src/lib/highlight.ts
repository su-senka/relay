/**
 * Where a search term sits in a text, matched the way the server searches: case and accents ignored ("cafe" finds "Café"); with `ignoreSpaces`, spaces on
 * either side ignored too, as the number is searched ("26001" finds "26 001").
 *
 * Returns [start, end) ranges in the original text, so the text itself is shown unchanged.
 */
export function matchRanges(text: string, term: string, ignoreSpaces = false): [number, number][] {
  const fold = (s: string) => s.normalize('NFD').replace(/\p{M}/gu, '').toLowerCase();
  const needle = ignoreSpaces ? fold(term).replace(/\s+/g, '') : fold(term.trim());
  if (!needle) return [];

  // The folded text, and for each of its characters the original index it came from.
  let folded = '';
  const origin: number[] = [];
  for (let i = 0; i < text.length; i++) {
    const part = ignoreSpaces && /\s/.test(text[i]) ? '' : fold(text[i]);
    folded += part;
    for (let k = 0; k < part.length; k++) origin.push(i);
  }

  const ranges: [number, number][] = [];
  for (let at = folded.indexOf(needle); at !== -1; at = folded.indexOf(needle, at + needle.length))
    ranges.push([origin[at], origin[at + needle.length - 1] + 1]);
  return ranges;
}
