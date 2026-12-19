import { describe, expect, it } from 'vitest';
import { act, renderHook } from '@testing-library/react';
import { usePrinting } from './usePrinting';

describe('usePrinting', () => {
  it('is on from beforeprint to afterprint, so the app prints in the light theme', () => {
    const { result } = renderHook(() => usePrinting());
    expect(result.current).toBe(false);

    // Set synchronously inside the event: the browser lays the page out right after it returns.
    window.dispatchEvent(new Event('beforeprint'));
    expect(result.current).toBe(true);

    act(() => {
      window.dispatchEvent(new Event('afterprint'));
    });
    expect(result.current).toBe(false);
  });
});
