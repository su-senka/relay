import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { act, renderHook } from '@testing-library/react';
import { clearAllDrafts, resetDraftPurgeForTests, useCommentDraft } from './useCommentDraft';

const KEY = 'relay.draft.comment.u1.5';
const stored = () => JSON.parse(localStorage.getItem(KEY) ?? 'null') as { html: string; savedAt: number } | null;

beforeEach(() => {
  vi.useFakeTimers();
  localStorage.clear();
  resetDraftPurgeForTests();
});
afterEach(() => {
  vi.useRealTimers();
  vi.restoreAllMocks();
});

describe('useCommentDraft', () => {
  it('saves after 500 ms of quiet, with the time, and restores it', () => {
    const { result, unmount } = renderHook(() => useCommentDraft('u1', 5));
    expect(result.current.read()).toBeNull();

    act(() => result.current.save('<p>pol</p>'));
    act(() => result.current.save('<p>polovina</p>'));
    act(() => void vi.advanceTimersByTime(499));
    expect(stored()).toBeNull();
    act(() => void vi.advanceTimersByTime(1));
    expect(stored()?.html).toBe('<p>polovina</p>');
    expect(stored()?.savedAt).toBeGreaterThan(0);
    expect(result.current.saved).toBe(true);
    unmount();

    const again = renderHook(() => useCommentDraft('u1', 5));
    expect(again.result.current.read()).toBe('<p>polovina</p>');
    expect(again.result.current.saved).toBe(true);
  });

  it('keeps drafts apart per person and per task', () => {
    const { result } = renderHook(() => useCommentDraft('u1', 5));
    act(() => result.current.save('<p>a</p>'));
    act(() => void vi.advanceTimersByTime(500));

    expect(renderHook(() => useCommentDraft('u2', 5)).result.current.read()).toBeNull();
    expect(renderHook(() => useCommentDraft('u1', 6)).result.current.read()).toBeNull();
  });

  it('an empty comment removes the key', () => {
    localStorage.setItem(KEY, JSON.stringify({ html: '<p>x</p>', savedAt: Date.now() }));
    const { result } = renderHook(() => useCommentDraft('u1', 5));

    act(() => result.current.save('<p></p>'));
    act(() => void vi.advanceTimersByTime(500));

    expect(localStorage.getItem(KEY)).toBeNull();
    expect(result.current.saved).toBe(false);
  });

  it('clear removes the key and cancels a write still waiting', () => {
    const { result } = renderHook(() => useCommentDraft('u1', 5));
    act(() => result.current.save('<p>a</p>'));
    act(() => result.current.clear());
    act(() => void vi.advanceTimersByTime(1000));

    expect(localStorage.getItem(KEY)).toBeNull();
  });

  it('writes out a pending draft when the component goes away', () => {
    const { result, unmount } = renderHook(() => useCommentDraft('u1', 5));
    act(() => result.current.save('<p>rychle pryc</p>'));
    unmount();

    expect(stored()?.html).toBe('<p>rychle pryc</p>');
  });

  it('does nothing until the user is known', () => {
    const { result } = renderHook(() => useCommentDraft(undefined, 5));
    act(() => result.current.save('<p>a</p>'));
    act(() => void vi.advanceTimersByTime(1000));

    expect(result.current.read()).toBeNull();
    expect(localStorage.length).toBe(0);
  });

  it('purges drafts older than 14 days once, and keeps younger ones', () => {
    const day = 24 * 60 * 60 * 1000;
    localStorage.setItem('relay.draft.comment.u1.1', JSON.stringify({ html: '<p>old</p>', savedAt: Date.now() - 15 * day }));
    localStorage.setItem('relay.draft.comment.u1.2', JSON.stringify({ html: '<p>new</p>', savedAt: Date.now() - 13 * day }));
    localStorage.setItem('relay.draft.comment.u1.3', 'not json');
    localStorage.setItem('other.key', 'keep');

    renderHook(() => useCommentDraft('u1', 5));

    expect(localStorage.getItem('relay.draft.comment.u1.1')).toBeNull();
    expect(localStorage.getItem('relay.draft.comment.u1.2')).not.toBeNull();
    expect(localStorage.getItem('relay.draft.comment.u1.3')).toBeNull();
    expect(localStorage.getItem('other.key')).toBe('keep');
  });

  it('survives a storage that throws', () => {
    vi.spyOn(Storage.prototype, 'getItem').mockImplementation(() => {
      throw new Error('blocked');
    });
    vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
      throw new Error('blocked');
    });
    const { result } = renderHook(() => useCommentDraft('u1', 5));

    expect(result.current.read()).toBeNull();
    act(() => result.current.save('<p>a</p>'));
    expect(() => act(() => void vi.advanceTimersByTime(500))).not.toThrow();
    expect(() => act(() => result.current.clear())).not.toThrow();
  });

  it('clearAllDrafts removes every tt.draft key and nothing else', () => {
    localStorage.setItem(KEY, '{}');
    localStorage.setItem('relay.draft.other', '{}');
    localStorage.setItem('relay.theme', 'dark');

    clearAllDrafts();

    expect(localStorage.length).toBe(1);
    expect(localStorage.getItem('relay.theme')).toBe('dark');
  });
});
