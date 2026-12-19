import { useMemo, useState, type ReactNode } from 'react';
import type { PaletteMode } from '@mui/material';
import { ColorModeContext } from './colorMode';

const storageKey = 'relay.colorMode';

function readStoredMode(): PaletteMode {
  const stored = window.localStorage.getItem(storageKey);
  return stored === 'dark' ? 'dark' : 'light';
}


export function ColorModeProvider({ children }: { children: ReactNode }) {
  const [mode, setMode] = useState<PaletteMode>(readStoredMode);

  const value = useMemo(
    () => ({
      mode,
      toggle: () => {
        setMode((prev) => {
          const next: PaletteMode = prev === 'light' ? 'dark' : 'light';
          window.localStorage.setItem(storageKey, next);
          return next;
        });
      },
    }),
    [mode],
  );

  return <ColorModeContext.Provider value={value}>{children}</ColorModeContext.Provider>;
}
