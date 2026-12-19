import { useEffect, useMemo, useState, type ReactNode } from 'react';
import type { PaletteMode } from '@mui/material';
import { ColorModeContext, type ColorModeContextValue, type ColorPreference } from './colorMode';

const storageKey = 'relay.colorMode';
const darkQuery = '(prefers-color-scheme: dark)';

function readStored(): PaletteMode | null {
  try {
    const stored = window.localStorage.getItem(storageKey);
    return stored === 'dark' || stored === 'light' ? stored : null;
  } catch {
    return null;
  }
}

function systemMode(): PaletteMode {
  return typeof window.matchMedia === 'function' && window.matchMedia(darkQuery).matches ? 'dark' : 'light';
}

/**
 * Follows the system appearance until the person picks one (account menu, or Appearance on the profile);
 * that choice is then stored and wins until they pick "Automatic" again. Nothing is stored for people who never touch the toggle, so their theme
 * keeps following the OS (including the evening switch to dark).
 */
export function ColorModeProvider({ children }: { children: ReactNode }) {
  const [override, setOverride] = useState<PaletteMode | null>(readStored);
  const [system, setSystem] = useState<PaletteMode>(systemMode);

  useEffect(() => {
    if (typeof window.matchMedia !== 'function') return;
    const query = window.matchMedia(darkQuery);
    const onChange = () => setSystem(query.matches ? 'dark' : 'light');
    query.addEventListener('change', onChange);
    return () => query.removeEventListener('change', onChange);
  }, []);

  const mode = override ?? system;

  const value = useMemo((): ColorModeContextValue => {
    const setPreference = (preference: ColorPreference) => {
      try {
        if (preference === 'system') window.localStorage.removeItem(storageKey);
        else window.localStorage.setItem(storageKey, preference);
      } catch {
        /* private mode: the choice lasts for this session only */
      }
      setOverride(preference === 'system' ? null : preference);
    };
    return {
      mode,
      preference: override ?? 'system',
      setPreference,
      toggle: () => setPreference(mode === 'light' ? 'dark' : 'light'),
    };
  }, [mode, override]);

  return <ColorModeContext.Provider value={value}>{children}</ColorModeContext.Provider>;
}
