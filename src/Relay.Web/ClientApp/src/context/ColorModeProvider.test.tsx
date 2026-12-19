import { afterEach, describe, expect, it, vi } from 'vitest';
import { act, render, screen } from '@testing-library/react';
import { ColorModeProvider } from './ColorModeProvider';
import { useColorMode } from './colorMode';

function Probe() {
  const { mode, toggle } = useColorMode();
  return (
    <button onClick={toggle} data-mode={mode}>
      toggle
    </button>
  );
}

function stubSystem(dark: boolean) {
  const listeners = new Set<() => void>();
  const query = {
    matches: dark,
    addEventListener: (_: string, fn: () => void) => listeners.add(fn),
    removeEventListener: (_: string, fn: () => void) => listeners.delete(fn),
  };
  vi.stubGlobal('matchMedia', () => query);
  return {
    flip: () => {
      query.matches = !query.matches;
      listeners.forEach((fn) => fn());
    },
  };
}

describe('ColorModeProvider', () => {
  afterEach(() => {
    vi.unstubAllGlobals();
    window.localStorage.clear();
  });

  it('follows the system appearance when nothing is stored', () => {
    stubSystem(true);
    render(<ColorModeProvider><Probe /></ColorModeProvider>);

    expect(screen.getByRole('button')).toHaveAttribute('data-mode', 'dark');
  });

  it('keeps following the system when it changes, until the person picks one', () => {
    const system = stubSystem(false);
    render(<ColorModeProvider><Probe /></ColorModeProvider>);
    expect(screen.getByRole('button')).toHaveAttribute('data-mode', 'light');

    act(() => system.flip());
    expect(screen.getByRole('button')).toHaveAttribute('data-mode', 'dark');
  });

  it('lets a stored choice win over the system, and stores a new one', () => {
    stubSystem(true);
    window.localStorage.setItem('relay.colorMode', 'light');
    render(<ColorModeProvider><Probe /></ColorModeProvider>);
    expect(screen.getByRole('button')).toHaveAttribute('data-mode', 'light');

    act(() => screen.getByRole('button').click());
    expect(screen.getByRole('button')).toHaveAttribute('data-mode', 'dark');
    expect(window.localStorage.getItem('relay.colorMode')).toBe('dark');
  });

  it('goes back to following the system on "Automatic"', () => {
    const system = stubSystem(false);
    window.localStorage.setItem('relay.colorMode', 'light');
    function Auto() {
      const { mode, preference, setPreference } = useColorMode();
      return (
        <button onClick={() => setPreference('system')} data-mode={mode} data-preference={preference}>
          auto
        </button>
      );
    }
    render(<ColorModeProvider><Auto /></ColorModeProvider>);
    expect(screen.getByRole('button')).toHaveAttribute('data-preference', 'light');

    act(() => screen.getByRole('button').click());
    expect(window.localStorage.getItem('relay.colorMode')).toBeNull();
    expect(screen.getByRole('button')).toHaveAttribute('data-preference', 'system');

    act(() => system.flip());
    expect(screen.getByRole('button')).toHaveAttribute('data-mode', 'dark');
  });
});
