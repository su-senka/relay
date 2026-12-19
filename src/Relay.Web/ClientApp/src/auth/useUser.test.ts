import { afterEach, describe, expect, it, vi } from 'vitest';
import { logout } from './useUser';

afterEach(() => {
  vi.unstubAllGlobals();
  localStorage.clear();
});

describe('logout', () => {
  it('removes every unsent draft before leaving, and keeps other settings', () => {
    localStorage.setItem('relay.draft.comment.u1.5', '{"html":"<p>x</p>","savedAt":1}');
    localStorage.setItem('relay.theme', 'dark');
    const assign = vi.fn();
    vi.stubGlobal('location', { assign });

    logout();

    expect(localStorage.getItem('relay.draft.comment.u1.5')).toBeNull();
    expect(localStorage.getItem('relay.theme')).toBe('dark');
    expect(assign).toHaveBeenCalledWith('/bff/logout');
  });
});
