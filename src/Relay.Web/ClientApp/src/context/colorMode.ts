import { createContext, useContext } from 'react';
import type { PaletteMode } from '@mui/material';

/** What the person chose: follow the system, or one appearance always. */
export type ColorPreference = 'system' | PaletteMode;

export interface ColorModeContextValue {
  /** The appearance in effect now. */
  mode: PaletteMode;
  preference: ColorPreference;
  setPreference: (preference: ColorPreference) => void;
  /** Switches to the other appearance and keeps it (the account menu's quick switch). */
  toggle: () => void;
}

export const ColorModeContext = createContext<ColorModeContextValue>({
  mode: 'light',
  preference: 'system',
  setPreference: () => {},
  toggle: () => {},
});

export function useColorMode() {
  return useContext(ColorModeContext);
}
