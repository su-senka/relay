import Link from '@tiptap/extension-link';
import StarterKit from '@tiptap/starter-kit';
import { isAllowedHref } from '../../lib/richText';
import { TextColor } from './textColor';

/**
 * Links: typing after a link is plain text again (the mark is not inclusive; StarterKit's
 * own link took `inclusive` from `autolink` and swallowed everything typed after a pasted URL).
 * Autolink on type and paste stays; only http, https and mailto.
 */
export const SafeLink = Link.extend({ inclusive: () => false }).configure({
  autolink: true,
  linkOnPaste: true,
  openOnClick: false,
  defaultProtocol: 'https',
  isAllowedUri: (url, { defaultValidate }) => defaultValidate(url) && (isAllowedHref(url) || !/^[a-z][a-z0-9+.-]*:/i.test(url)),
  HTMLAttributes: { target: '_blank', rel: 'noopener noreferrer' },
});

// Underline is off: an underline now means a link.
export const editorExtensions = [StarterKit.configure({ link: false, underline: false }), SafeLink, TextColor];
