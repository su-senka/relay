import { afterEach, describe, expect, it } from 'vitest';
import { Editor } from '@tiptap/core';
import { editorExtensions } from './extensions';

// The shared editor's link and colour rules.
let editor: Editor | null = null;
const make = (content: string) => (editor = new Editor({ extensions: editorExtensions, content }));
afterEach(() => editor?.destroy());

describe('editor extensions', () => {
  it('types plain text after a link, not more link (the bug)', () => {
    const e = make('<p><a href="https://example.com">link</a></p>');
    e.commands.setTextSelection(e.state.doc.content.size - 1);
    e.commands.insertContent(' and more');

    expect(e.getHTML()).toContain('>link</a> and more</p>');
  });

  it('opens links in a new tab, safely', () => {
    const html = make('<p><a href="https://example.com">x</a></p>').getHTML();
    expect(html).toContain('target="_blank"');
    expect(html).toContain('rel="noopener noreferrer"');
  });

  it('drops a link to anything but http, https or mailto', () => {
    expect(make('<p><a href="javascript:alert(1)">x</a></p>').getHTML()).not.toContain('href');
    expect(make('<p><a href="mailto:jan@example.com">x</a></p>').getHTML()).toContain('href="mailto:jan@example.com"');
  });

  it('keeps a colour as its name and drops an unknown one', () => {
    const html = make('<p><span data-color="red">a</span><span data-color="pink">b</span></p>').getHTML();
    expect(html).toBe('<p><span data-color="red">a</span>b</p>');
  });

  it('writes no underline (an underline means a link)', () => {
    expect(make('<p><u>a</u></p>').getHTML()).toBe('<p>a</p>');
  });
});
