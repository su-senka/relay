import type { Theme } from '@mui/material/styles';

/**
 * Text colours the editor offers. Stored as a name, `<span data-color="red">`, and drawn from `theme.app.data` per
 * mode, because no one hex reads at 4.5:1 on both the light and the dark card. The server keeps
 * the same names (RichHtmlPolicy.cs) and writes the light hex into mail.
 */
export const TEXT_COLORS = [
  { name: 'red', label: 'Red', token: 'danger' },
  { name: 'orange', label: 'Orange', token: 'approaching' },
  { name: 'green', label: 'Green', token: 'done' },
  { name: 'blue', label: 'Blue', token: 'info' },
  { name: 'violet', label: 'Violet', token: 'review' },
] as const;

export type TextColorName = (typeof TEXT_COLORS)[number]['name'];

export const isTextColor = (value: string | null | undefined): value is TextColorName =>
  TEXT_COLORS.some((c) => c.name === value);

export const textColorHex = (theme: Theme, name: TextColorName): string =>
  theme.app.data[TEXT_COLORS.find((c) => c.name === name)!.token];

/**
 * The kinds of reference a `span[data-ref]` may carry: an assignment
 * by its int id, a person by their AD GUID. The server's `RichHtmlPolicy.RefKinds` is the same list.
 */
export const REF_KINDS = ['assignment', 'person'] as const;

export type RefKind = (typeof REF_KINDS)[number];

const GUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

export const isRefKind = (value: string | null | undefined): value is RefKind => REF_KINDS.some((k) => k === value);

/** Is `id` a valid `data-id` for `kind`? The same rule as `RichHtmlPolicy.IsValidRefId`. */
export function isValidRefId(kind: RefKind, id: string | null | undefined): boolean {
  if (id == null) return false;
  if (kind === 'assignment') return /^\d+$/.test(id) && Number(id) > 0;
  return GUID.test(id) && !/^[0-]+$/.test(id);
}

/** The only link targets rich text keeps; the server allows the same three. */
export const isAllowedHref = (href: string): boolean => /^(https?:|mailto:)/i.test(href.trim());

/**
 * What a person typed into the link dialog, as an href: kept when it already has http, https or
 * mailto; an e-mail address gets mailto:, anything else that looks like an address gets https://.
 * Null for an empty value, a space, or another scheme (javascript:, ftp:, …).
 */
export function normalizeHref(input: string): string | null {
  const value = input.trim();
  if (!value || /\s/.test(value)) return null;
  if (/^[a-z][a-z0-9+.-]*:/i.test(value)) return isAllowedHref(value) ? value : null;
  if (/^[^@/]+@[^@/]+\.[^@/]+$/.test(value)) return `mailto:${value}`;
  return `https://${value}`;
}

/**
 * How rich text looks wherever it is shown, and inside the editor: paragraph and list rhythm,
 * links in ink with a permanent underline that wrap
 * anywhere, and the named text colours in this mode's shade.
 */
export function richContentSx(theme: Theme, gap: string) {
  return {
    overflowWrap: 'anywhere',
    '& p': { margin: `0 0 ${gap}` },
    '& p:last-child': { marginBottom: 0 },
    '& ul, & ol': { paddingLeft: '1.5em', margin: `0 0 ${gap}` },
    '& li p': { margin: 0 },
    '& a': {
      color: theme.palette.text.primary,
      textDecoration: 'underline',
      textUnderlineOffset: '0.15em',
      '&:focus-visible': { outline: `2px solid ${theme.app.data.focus}`, outlineOffset: 2, borderRadius: '2px' },
    },
    ...Object.fromEntries(TEXT_COLORS.map((c) => [`& [data-color="${c.name}"]`, { color: textColorHex(theme, c.name) }])),
  };
}

// A paragraph with nothing in it: Tiptap writes `<p></p>` for an empty line, pasted text may bring
// `<p><br></p>` or `&nbsp;`.
const EMPTY_PARAGRAPH = String.raw`<p>(?:\s|&nbsp;|<br\s*/?>)*</p>`;
const EDGE_EMPTY_PARAGRAPHS = new RegExp(`^(?:\\s*${EMPTY_PARAGRAPH})+|(?:${EMPTY_PARAGRAPH}\\s*)+$`, 'g');

/**
 * Rich text without the empty lines at its start and end (Enter pressed before sending), so a
 * comment is stored as written. Empty lines between paragraphs stay. All-empty text becomes ''.
 */
export function trimEmptyParagraphs(html: string): string {
  return html.trim().replace(EDGE_EMPTY_PARAGRAPHS, '').trim();
}

/** True when the text holds no paragraph with content (`''`, `<p></p>`, several empty lines). */
export const isEmptyRichText = (html: string): boolean => trimEmptyParagraphs(html) === '';
