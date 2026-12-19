import type { CSSProperties } from 'react';
import type { PaletteMode } from '@mui/material';
import { createTheme } from '@mui/material';
import { csCZ } from '@mui/material/locale';
import { components } from './components';
import { getPalette } from './palette';
import { typography } from './typography';
import { blur, dataPalette, easing, elevation, materials, motion, radius } from './tokens';

type AppTokens = {
  radius: Record<keyof typeof radius, number>;
  elevation: Record<keyof (typeof elevation)['light'], string>;
  materials: Record<keyof (typeof materials)['light'], string>;
  data: Record<keyof (typeof dataPalette)['light'], string>;
  blur: string;
  easing: string;
  motion: typeof motion;
};

declare module '@mui/material/styles' {
  interface Theme {
    app: AppTokens;
  }
  interface ThemeOptions {
    app?: AppTokens;
  }
  interface TypographyVariants {
    metric: CSSProperties;
    metricLead: CSSProperties;
  }
  interface TypographyVariantsOptions {
    metric?: CSSProperties;
    metricLead?: CSSProperties;
  }
}

declare module '@mui/material/Typography' {
  interface TypographyPropsVariantOverrides {
    metric: true;
    metricLead: true;
  }
}

export function buildTheme(mode: PaletteMode) {
  return createTheme(
    {
      palette: getPalette(mode),
      typography,
      shape: { borderRadius: radius.control },
      spacing: 8,
      // Breakpoints in em, so the layout follows the browser's text size as well as the window:
      // at 200% text a 1440px window lays out like a 720px one, instead of squeezing a desktop
      // layout around text twice the size. (In a media query, em is the browser's default font
      // size; MUI's px defaults ÷ 16.)
      breakpoints: { unit: 'em', values: { xs: 0, sm: 37.5, md: 56.25, lg: 75, xl: 96 } },
      app: {
        radius,
        elevation: elevation[mode],
        materials: materials[mode],
        data: dataPalette[mode],
        blur,
        easing,
        motion,
      },
      components,
    },
    csCZ,
  );
}
