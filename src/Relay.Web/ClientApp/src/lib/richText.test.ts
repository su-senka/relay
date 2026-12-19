import { describe, expect, it } from 'vitest';
import { isEmptyRichText, normalizeHref, trimEmptyParagraphs } from './richText';
import { safeHtml } from './sanitize';

describe('normalizeHref', () => {
  it.each([
    ['https://relay.example.com/a', 'https://relay.example.com/a'],
    ['http://intranet/x', 'http://intranet/x'],
    ['mailto:jan@example.com', 'mailto:jan@example.com'],
    ['jan@example.com', 'mailto:jan@example.com'],
    ['www.example.org', 'https://www.example.org'],
    ['  relay.example.com  ', 'https://relay.example.com'],
  ])('%s → %s', (input, href) => expect(normalizeHref(input)).toBe(href));

  it.each(['', '   ', 'javascript:alert(1)', 'ftp://x.example', 'two words'])('refuses %j', (input) =>
    expect(normalizeHref(input)).toBeNull());
});

// The client half of RichHtmlPolicy.
describe('safeHtml', () => {
  it('keeps http, https and mailto links and opens them safely', () => {
    const html = safeHtml('<a href="https://x.cz">a</a>');
    expect(html).toContain('href="https://x.cz"');
    expect(html).toContain('target="_blank"');
    expect(html).toContain('rel="noopener noreferrer"');
  });

  it('drops other link targets, styles, classes and handlers', () => {
    const html = safeHtml('<a href="ftp://x.example" onclick="x()">a</a><span style="color:red" class="c">b</span>');
    expect(html).not.toMatch(/href|onclick|style|class/);
  });

  it('keeps a known colour name only', () => {
    expect(safeHtml('<span data-color="green">a</span>')).toBe('<span data-color="green">a</span>');
    expect(safeHtml('<span data-color="pink">a</span>')).toBe('<span>a</span>');
  });
});

describe('trimEmptyParagraphs', () => {
  it('drops empty lines at the start and end, keeps the ones between', () => {
    expect(trimEmptyParagraphs('<p></p><p>Hello</p><p></p><p>world</p><p><br></p><p>&nbsp;</p>')).toBe('<p>Hello</p><p></p><p>world</p>');
  });

  it('leaves text without edge empty lines alone', () => {
    expect(trimEmptyParagraphs('<p>Hello</p><ul><li><p>a</p></li></ul>')).toBe('<p>Hello</p><ul><li><p>a</p></li></ul>');
  });

  it('makes all-empty text empty', () => {
    expect(trimEmptyParagraphs('<p></p><p></p>')).toBe('');
    expect(isEmptyRichText('<p></p><p><br></p>')).toBe(true);
    expect(isEmptyRichText('')).toBe(true);
    expect(isEmptyRichText('<p>x</p>')).toBe(false);
  });
});

describe('references', () => {
  const guid = '7c9e6679-7425-40de-944b-e07fc1f90ae7';

  it.each([
    ['assignment', '123'],
    ['person', guid],
  ])('keeps a valid %s reference', (kind, id) => {
    expect(safeHtml(`<p><span data-ref="${kind}" data-id="${id}">x</span></p>`)).toBe(`<p><span data-ref="${kind}" data-id="${id}">x</span></p>`);
  });

  it.each([
    ['department', '5'],
    ['assignment', 'abc'],
    ['assignment', '0'],
    ['person', '00000000-0000-0000-0000-000000000000'],
    ['person', '42'],
  ])('drops an invalid reference (%s %s) and keeps its text', (kind, id) => {
    expect(safeHtml(`<p><span data-ref="${kind}" data-id="${id}">#x</span></p>`)).toBe('<p><span>#x</span></p>');
  });

  it('keeps only the reference when a span has a colour too', () => {
    expect(safeHtml('<span data-ref="assignment" data-id="7" data-color="red">#x</span>')).toBe('<span data-ref="assignment" data-id="7">#x</span>');
  });

  it('only a span carries a reference', () => {
    expect(safeHtml('<p data-ref="assignment" data-id="5">x</p>')).toBe('<p>x</p>');
  });
});
