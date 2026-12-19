import { Mark, mergeAttributes } from '@tiptap/core';
import { isTextColor } from '../../lib/richText';

/**
 * Text colour as a name: `<span data-color="red">`, never an inline style, so each mode can draw
 * it in its own shade. A span with an unknown name isn't a colour.
 */
export const TextColor = Mark.create({
  name: 'textColor',

  addAttributes() {
    return {
      color: {
        default: null,
        parseHTML: (element) => {
          const color = element.getAttribute('data-color');
          return isTextColor(color) ? color : null;
        },
        renderHTML: (attributes) => (attributes.color ? { 'data-color': attributes.color } : {}),
      },
    };
  },

  parseHTML() {
    return [{ tag: 'span[data-color]', getAttrs: (element) => (isTextColor(element.getAttribute('data-color')) ? null : false) }];
  },

  renderHTML({ HTMLAttributes }) {
    return ['span', mergeAttributes(HTMLAttributes), 0];
  },
});
