import { useCallback, useEffect, useReducer, useRef } from 'react';
import { isEmptyRichText } from '../lib/richText';

/**
 * An unsent comment kept per assignment in the browser, as GitHub and
 * Jira do. Drafts are per device by design: no server copy. Every storage access is wrapped,
 * because private mode and blocked site data make localStorage throw.
 */

const PREFIX = 'relay.draft.';
const MAX_AGE_MS = 14 * 24 * 60 * 60 * 1000;
const SAVE_DELAY_MS = 500;

const draftKey = (userId: string, assignmentId: number) => `${PREFIX}comment.${userId}.${assignmentId}`;

function safely<T>(action: () => T, fallback: T): T {
  try {
    return action();
  } catch {
    return fallback;
  }
}

/** Every key this app keeps drafts under, whatever it holds. */
function draftKeys(): string[] {
  return safely(() => {
    const keys: string[] = [];
    for (let i = 0; i < localStorage.length; i++) {
      const key = localStorage.key(i);
      if (key?.startsWith(PREFIX)) keys.push(key);
    }
    return keys;
  }, []);
}

/** Logout: a shared office PC must not show the previous person's drafts. */
export function clearAllDrafts(): void {
  for (const key of draftKeys()) safely(() => localStorage.removeItem(key), undefined);
}

let purged = false;

/** Once per page load: drafts older than 14 days (or unreadable ones) go. */
function purgeOldDrafts(now = Date.now()): void {
  if (purged) return;
  purged = true;
  for (const key of draftKeys()) {
    const savedAt = safely(() => (JSON.parse(localStorage.getItem(key) ?? 'null') as { savedAt?: unknown } | null)?.savedAt, undefined);
    if (typeof savedAt !== 'number' || now - savedAt > MAX_AGE_MS) safely(() => localStorage.removeItem(key), undefined);
  }
}

/** Test hook: lets the once-per-page-load purge run again. */
export function resetDraftPurgeForTests(): void {
  purged = false;
}

function readDraft(key: string): string | null {
  return safely(() => {
    const raw = localStorage.getItem(key);
    if (!raw) return null;
    const html = (JSON.parse(raw) as { html?: unknown }).html;
    return typeof html === 'string' && !isEmptyRichText(html) ? html : null;
  }, null);
}

/**
 * `userId` is undefined while the user loads: then nothing is read or written. `save` is debounced;
 * a pending write is flushed when the key changes or the component goes away, so typing just before
 * leaving is not lost. `saved` is true while a non-empty draft is stored.
 */
export function useCommentDraft(userId: string | undefined, assignmentId: number) {
  const key = userId ? draftKey(userId, assignmentId) : null;
  const [, rerender] = useReducer((n: number) => n + 1, 0);
  const pending = useRef<{ key: string; html: string } | null>(null);
  const timer = useRef<ReturnType<typeof setTimeout> | undefined>(undefined);

  useEffect(() => purgeOldDrafts(), []);

  const flush = useCallback(() => {
    clearTimeout(timer.current);
    const p = pending.current;
    pending.current = null;
    if (!p) return;
    safely(() => {
      if (isEmptyRichText(p.html)) localStorage.removeItem(p.key);
      else localStorage.setItem(p.key, JSON.stringify({ html: p.html, savedAt: Date.now() }));
    }, undefined);
    rerender();
  }, []);

  // A pending write belongs to the key it was typed under: write it out before the key changes.
  useEffect(() => flush, [key, flush]);

  const read = useCallback(() => (key ? readDraft(key) : null), [key]);

  const save = useCallback(
    (html: string) => {
      if (!key) return;
      pending.current = { key, html };
      clearTimeout(timer.current);
      timer.current = setTimeout(flush, SAVE_DELAY_MS);
    },
    [key, flush],
  );

  const clear = useCallback(() => {
    clearTimeout(timer.current);
    pending.current = null;
    if (key) safely(() => localStorage.removeItem(key), undefined);
    rerender();
  }, [key]);

  const saved = key ? readDraft(key) !== null : false;
  return { read, save, clear, saved };
}
