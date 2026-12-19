import { alpha, type PaletteMode, type PaletteOptions } from '@mui/material';
import { dataPalette, neutral } from './tokens';

/**
 * Two hand-stepped palettes rather than one flipped programmatically. The accent is ink
 *: near-black in light mode, near-white in dark, so the
 * primary button and the active nav item never borrow a status hue. MUI's `error`, `warning`,
 * `info` and `success` slots (alerts) take the status tokens; their light/dark variants are
 * derived by MUI.
 */
export function getPalette(mode: PaletteMode): PaletteOptions {
  const data = dataPalette[mode];

  if (mode === 'dark') {
    return {
      mode,
      primary: {
        main: neutral[50],
        light: neutral[0],
        dark: neutral[300],
        contrastText: neutral[950],
      },
      secondary: { main: neutral[300], contrastText: neutral[950] },
      error: { main: data.danger },
      warning: { main: data.warning },
      info: { main: data.info },
      success: { main: data.success },
      background: { default: neutral[950], paper: neutral[900] },
      text: {
        primary: neutral[50],
        secondary: neutral[400],
        disabled: neutral[600],
      },
      divider: 'rgba(255, 255, 255, 0.10)',
      action: {
        hover: 'rgba(255, 255, 255, 0.06)',
        selected: 'rgba(255, 255, 255, 0.10)',
        focus: alpha(data.focus, 0.32),
        disabled: neutral[700],
        disabledBackground: 'rgba(255, 255, 255, 0.08)',
      },
    };
  }

  return {
    mode,
    primary: {
      main: neutral[900],
      light: neutral[700],
      dark: neutral[950],
      contrastText: neutral[0],
    },
    secondary: { main: neutral[600], contrastText: neutral[0] },
    error: { main: data.danger },
    warning: { main: data.warning },
    info: { main: data.info },
    success: { main: data.success },
    background: { default: neutral[100], paper: neutral[0] },
    text: {
      primary: neutral[900],
      secondary: neutral[600],
      disabled: neutral[400],
    },
    divider: 'rgba(0, 0, 0, 0.08)',
    action: {
      hover: 'rgba(0, 0, 0, 0.04)',
      selected: 'rgba(0, 0, 0, 0.06)',
      focus: alpha(data.focus, 0.24),
      disabled: neutral[400],
      disabledBackground: neutral[150],
    },
  };
}
