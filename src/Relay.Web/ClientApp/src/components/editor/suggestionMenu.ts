import type { ReactNode } from 'react';
import { computePosition, flip, offset, shift } from '@floating-ui/dom';
import { ReactRenderer } from '@tiptap/react';
import type { SuggestionKeyDownProps, SuggestionOptions, SuggestionProps } from '@tiptap/suggestion';
import { SuggestionMenu } from './SuggestionList';

export interface SuggestionSource<T> {
  /** The list's accessible name. */
  label: string;
  /** Results for the typed text; called debounced, each query once per editor. */
  search: (query: string) => Promise<T[]>;
  /** With an empty query: search anyway (true), or show this hint. Asked each time the menu opens. */
  emptyQuery: () => true | { hint: string };
  keyOf: (item: T) => string;
  renderItem: (item: T, active: boolean) => ReactNode;
  /** The node attributes the picked item inserts. */
  attrsOf: (item: T) => Record<string, unknown>;
}

const DEBOUNCE_MS = 250;
const MAX_ROWS = 8;
let menuCount = 0;

/**
 * Tiptap's `render` for a suggestion: mounts {@link SuggestionMenu} on the page, under the caret, and
 * does the fetching itself (debounced, cached per query) so it can say "Searching…" while it waits.
 */
export function createSuggestionRender<T>(source: SuggestionSource<T>): NonNullable<SuggestionOptions['render']> {
  return () => {
    const id = `relay-suggest-${++menuCount}`;
    const cache = new Map<string, T[]>();
    let renderer: ReactRenderer | null = null;
    let props: SuggestionProps | null = null;
    let query = '';
    let items: T[] = [];
    let index = 0;
    let loading = false;
    let dismissed = false;
    let first = true;
    let timer: ReturnType<typeof setTimeout> | undefined;

    const pick = (item: T) => props?.command(source.attrsOf(item));
    const emptyHint = () => {
      const rule = source.emptyQuery();
      return rule === true ? undefined : rule.hint;
    };
    const hint = () => (query === '' ? emptyHint() : undefined);
    // Spaces are allowed (a number "26 001", a name "Sam Car"); once a query with a space finds nothing,
    // the person is just writing, so the menu steps aside.
    const hidden = () => dismissed || (!loading && items.length === 0 && /\s/.test(query));

    const draw = () => {
      if (!renderer || !props) return;
      const el = renderer.element as HTMLElement;
      const dom = props.editor.view.dom;
      el.style.display = hidden() ? 'none' : '';
      if (hidden() || items.length === 0) {
        dom.removeAttribute('aria-activedescendant');
        dom.setAttribute('aria-expanded', 'false');
      } else {
        dom.setAttribute('aria-controls', id);
        dom.setAttribute('aria-expanded', 'true');
        dom.setAttribute('aria-activedescendant', `${id}-${index}`);
      }
      renderer.updateProps({
        id,
        label: source.label,
        items,
        index,
        loading,
        hint: hint(),
        keyOf: source.keyOf,
        renderItem: source.renderItem,
        onPick: pick,
      });
      const rect = props.clientRect?.();
      if (!rect || hidden()) return;
      void computePosition({ getBoundingClientRect: () => rect }, el, {
        strategy: 'fixed',
        placement: 'bottom-start',
        middleware: [offset(4), flip(), shift({ padding: 8 })],
      }).then(({ x, y }) => Object.assign(el.style, { left: `${x}px`, top: `${y}px` }));
    };

    const update = (next: SuggestionProps) => {
      props = next;
      const q = next.query.trim();
      if (!first && q === query) return draw();
      first = false;
      query = q;
      index = 0;
      clearTimeout(timer);
      const cached = cache.get(q);
      if (cached) {
        items = cached;
        loading = false;
      } else if (q === '' && emptyHint() !== undefined) {
        items = [];
        loading = false;
      } else {
        loading = true;
        timer = setTimeout(() => {
          source
            .search(q)
            .then((found) => found.slice(0, MAX_ROWS))
            .catch(() => [] as T[])
            .then((found) => {
              cache.set(q, found);
              if (query !== q) return;
              items = found;
              loading = false;
              draw();
            });
        }, DEBOUNCE_MS);
      }
      draw();
    };

    return {
      onStart: (next) => {
        renderer = new ReactRenderer(SuggestionMenu as never, { editor: next.editor, props: {} });
        const el = renderer.element as HTMLElement;
        // Above MUI dialogs (modal 1300): the editor is in one on "New task" and in the inspector.
        Object.assign(el.style, { position: 'fixed', left: '0px', top: '0px', zIndex: '1301' });
        document.body.appendChild(el);
        update(next);
      },
      onUpdate: update,
      onKeyDown: ({ event }: SuggestionKeyDownProps) => {
        if (event.key === 'Escape') {
          if (dismissed) return false;
          dismissed = true;
          draw();
          return true;
        }
        if (hidden() || items.length === 0) return false;
        if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
          index = (index + (event.key === 'ArrowDown' ? 1 : items.length - 1)) % items.length;
          draw();
          return true;
        }
        if (event.key === 'Enter' || event.key === 'Tab') {
          pick(items[index]);
          return true;
        }
        return false;
      },
      onExit: () => {
        clearTimeout(timer);
        const dom = props?.editor.view.dom;
        dom?.removeAttribute('aria-activedescendant');
        dom?.removeAttribute('aria-controls');
        dom?.removeAttribute('aria-expanded');
        renderer?.element.remove();
        renderer?.destroy();
        renderer = null;
        props = null;
      },
    };
  };
}
