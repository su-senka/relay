import { alpha, type PaletteMode, type PaletteOptions } from '@mui/material';
import { gray, green, semantic } from './tokens';


export function getPalette(mode: PaletteMode): PaletteOptions {
  const s = semantic[mode];

  if (mode === 'dark') {
    return {
      mode,
      primary: { main: green[500], contrastText: '#FFFFFF' },
      secondary: { main: gray[400], contrastText: gray[950] },
      error: { main: s.error },
      warning: { main: s.warning },
      info: { main: s.info },
      success: { main: s.success },
      background: { default: gray[950], paper: gray[900] },
      text: { primary: gray[50], secondary: gray[400] },
      divider: gray[800],
      action: {
        hover: alpha(green[400], 0.12),
        selected: alpha(green[500], 0.24),
        focus: alpha(green[400], 0.18),
      },
    };
  }

  return {
    mode,
    primary: { main: green[500], contrastText: '#FFFFFF' },
    secondary: { main: gray[600], contrastText: '#FFFFFF' },
    error: { main: s.error },
    warning: { main: s.warning },
    info: { main: s.info },
    success: { main: s.success },
    background: { default: gray[50], paper: '#FFFFFF' },
    text: { primary: gray[900], secondary: gray[600] },
    divider: gray[200],
    action: {
      hover: alpha(green[500], 0.08),
      selected: alpha(green[500], 0.16),
      focus: alpha(green[500], 0.12),
    },
  };
}
