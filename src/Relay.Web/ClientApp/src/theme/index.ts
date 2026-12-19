import type { PaletteMode } from '@mui/material';
import { createTheme } from '@mui/material';
import { csCZ } from '@mui/material/locale';
import { components } from './components';
import { getPalette } from './palette';
import { typography } from './typography';

export function buildTheme(mode: PaletteMode) {
  return createTheme(
    {
      palette: getPalette(mode),
      typography,
      shape: { borderRadius: 8 },
      components,
    },
    csCZ,
  );
}
