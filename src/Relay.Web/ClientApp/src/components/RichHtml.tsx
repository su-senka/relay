import { useMemo } from 'react';
import { Box, type SxProps, type Theme } from '@mui/material';
import parse, { Element, type DOMNode } from 'html-react-parser';
import { isRefKind, richContentSx } from '../lib/richText';
import { safeHtml } from '../lib/sanitize';
import { RefChip } from './refs/RefChip';
import { assignmentRefIds, RefsContext, useRefs } from './refs/useRefs';

/** The text of a parsed node and its children. */
function textOf(nodes: DOMNode[]): string {
  return nodes.map((n) => ('data' in n && typeof n.data === 'string' ? n.data : n instanceof Element ? textOf(n.children as DOMNode[]) : '')).join('');
}

/**
 * Stored rich text (a comment, Description, a note), sanitized and styled the one way. A reference
 * becomes a chip; all of one text's `#` chips are
 * resolved in one request.
 */
export function RichHtml({ html, gap = '0.6em', sx }: { html: string; gap?: string; sx?: SxProps<Theme> }) {
  const clean = useMemo(() => safeHtml(html), [html]);
  const ids = useMemo(() => assignmentRefIds(clean), [clean]);
  const refs = useRefs(ids);
  const content = useMemo(
    () =>
      parse(clean, {
        replace: (node) => {
          if (!(node instanceof Element) || node.name !== 'span') return;
          const kind = node.attribs['data-ref'];
          const id = node.attribs['data-id'];
          if (!isRefKind(kind) || !id) return;
          return <RefChip kind={kind} id={id} fallback={textOf(node.children as DOMNode[])} />;
        },
      }),
    [clean],
  );
  const context = useMemo(() => ({ refs }), [refs]);

  return (
    <RefsContext.Provider value={context}>
      <Box sx={[(t) => richContentSx(t, gap), ...(Array.isArray(sx) ? sx : [sx])]}>{content}</Box>
    </RefsContext.Provider>
  );
}
