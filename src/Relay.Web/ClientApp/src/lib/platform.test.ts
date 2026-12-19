import { afterEach, describe, expect, it, vi } from 'vitest';
import { isMac } from './platform';

afterEach(() => vi.unstubAllGlobals());

describe('isMac', () => {
  it.each([
    [{ platform: 'MacIntel' }, true],
    [{ platform: 'Win32' }, false],
    [{ platform: 'Linux x86_64' }, false],
    // userAgentData wins over the older platform string.
    [{ platform: 'Win32', userAgentData: { platform: 'macOS' } }, true],
    [{ platform: 'MacIntel', userAgentData: { platform: 'Windows' } }, false],
  ])('reads %o as %s', (nav, expected) => {
    vi.stubGlobal('navigator', nav);
    expect(isMac()).toBe(expected);
  });
});
