import DOMPurify from 'dompurify';
import { isAllowedHref, isRefKind, isTextColor, isValidRefId } from './richText';

// The client half of the rich-text rule. It also guards text
// stored before the server sanitized Description.
DOMPurify.addHook('afterSanitizeAttributes', (node) => {
  if (node.tagName === 'A') {
    const href = node.getAttribute('href');
    if (href !== null && !isAllowedHref(href)) node.removeAttribute('href');
    // A link opens in a new tab and can't reach back at the app.
    node.setAttribute('target', '_blank');
    node.setAttribute('rel', 'noopener noreferrer');
  }
  // A reference: kept only on a span, with a known kind and an id valid
  // for it; it wins over a colour. The same rule as the server's RichHtmlPolicy.
  if (node.hasAttribute('data-ref') || node.hasAttribute('data-id')) {
    const kind = node.getAttribute('data-ref');
    if (node.tagName === 'SPAN' && isRefKind(kind) && isValidRefId(kind, node.getAttribute('data-id'))) node.removeAttribute('data-color');
    else {
      node.removeAttribute('data-ref');
      node.removeAttribute('data-id');
    }
  }
  if (node.hasAttribute('data-color') && !isTextColor(node.getAttribute('data-color'))) node.removeAttribute('data-color');
});

const config = {
  ALLOWED_ATTR: ['href', 'data-color', 'data-ref', 'data-id', 'start', 'target', 'rel'],
  ALLOW_DATA_ATTR: false,
};

export const safeHtml = (raw: string): string => DOMPurify.sanitize(raw, config);
