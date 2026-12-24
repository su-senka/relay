import { alpha, buttonClasses } from '@mui/material';
import type { Components, Theme } from '@mui/material/styles';
import { blur, dataPalette, easing, elevation, materials, neutral, radius } from './tokens';

const shell = (theme: Theme) => ({
  material: materials[theme.palette.mode],
  depth: elevation[theme.palette.mode],
});

/** A text field's own fill: white on a white card in light mode, a 4% lift in dark mode. */
const fieldFill = (theme: Theme) => (theme.palette.mode === 'dark' ? alpha(neutral[0], 0.04) : neutral[0]);

/** Table header tint. Translucent in dark mode: a sticky header lays it over the paper colour. */
export const tableHeadFill = (theme: Theme) => (theme.palette.mode === 'dark' ? alpha(neutral[0], 0.03) : neutral[50]);

/** Switch sizes: the thumb is inset 2px on every side, so travel is width - thumb - 4. */
const switchSizes = {
  medium: { width: 40, height: 24, thumb: 20 },
  small: { width: 32, height: 20, thumb: 16 },
} as const;

const switchGeometry = ({ width, height, thumb }: { width: number; height: number; thumb: number }) => {
  const inset = (height - thumb) / 2;
  return {
    width,
    height,
    padding: 0,
    '& .MuiSwitch-switchBase': {
      padding: inset,
      '&.Mui-checked': { transform: `translateX(${width - thumb - 2 * inset}px)` },
    },
    '& .MuiSwitch-thumb': { width: thumb, height: thumb },
  };
};

export const components: Components<Theme> = {
  MuiCssBaseline: {
    styleOverrides: {
      html: { WebkitFontSmoothing: 'antialiased', MozOsxFontSmoothing: 'grayscale' },
      body: {
        textRendering: 'optimizeLegibility',
        scrollbarColor: `${neutral[300]} transparent`,
      },
      '::selection': { background: alpha(dataPalette.light.focus, 0.24) },
      '*::-webkit-scrollbar': { width: 10, height: 10 },
      '*::-webkit-scrollbar-thumb': {
        borderRadius: 999,
        border: '3px solid transparent',
        backgroundClip: 'content-box',
        backgroundColor: neutral[300],
      },
      '*::-webkit-scrollbar-thumb:hover': { backgroundColor: neutral[400] },
      '*::-webkit-scrollbar-track': { background: 'transparent' },
      // Print: what only works on a screen (navigation, toolbars, buttons) stays off the paper;
      // `.print-only` is the reverse, for what only paper needs (how many rows it holds).
      '.print-only': { display: 'none' },
      '@media print': {
        '.no-print': { display: 'none !important' },
        '.print-only': { display: 'block !important' },
        'html, body': { background: 'white !important' },
      },
      // Reduce Motion: state still changes, it just stops travelling. Transitions, the skeleton
      // pulse and the micro-interactions (`.relay-motion`, see `motion` in tokens) are neutralised;
      // a `.relay-motion` keyframe jumps to its last frame, so what it reveals still appears and what
      // it hides still goes. Indeterminate progress keeps spinning because it is the only signal
      // that work is under way.
      '@media (prefers-reduced-motion: reduce)': {
        '*, *::before, *::after': {
          transitionDuration: '0.01ms !important',
          transitionDelay: '0ms !important',
          scrollBehavior: 'auto !important',
        },
        '.MuiSkeleton-root': { animation: 'none !important' },
        '.relay-motion': {
          animationDuration: '0.01ms !important',
          animationDelay: '0ms !important',
        },
      },
    },
  },

  // The keyboard focus ring, one for every button-like thing (buttons, icon buttons, list items,
  // cards that are ButtonBase). The focus blue as an offset outline, never a fill, so it cannot
  // be mistaken for the Ongoing blue.
  MuiButtonBase: {
    styleOverrides: {
      root: ({ theme }) => ({
        '&.Mui-focusVisible': { outline: `2px solid ${theme.app.data.focus}`, outlineOffset: 2 },
      }),
    },
  },

  MuiAppBar: {
    defaultProps: { elevation: 0, color: 'inherit' },
    styleOverrides: {
      root: ({ theme }) => ({
        backgroundColor: shell(theme).material.chrome,
        backdropFilter: blur,
        WebkitBackdropFilter: blur,
        color: theme.palette.text.primary,
        borderBottom: `1px solid ${theme.palette.divider}`,
        boxShadow: 'none',
        backgroundImage: 'none',
      }),
    },
  },

  MuiToolbar: {
    styleOverrides: {
      // MUI raises the toolbar to 64 from `sm`; keep it at 56 at every width.
      root: ({ theme }) => ({ minHeight: 56, [theme.breakpoints.up('sm')]: { minHeight: 56 } }),
    },
  },

  MuiDrawer: {
    styleOverrides: {
      paper: ({ theme }) => ({
        backgroundColor: shell(theme).material.sidebar,
        backdropFilter: blur,
        WebkitBackdropFilter: blur,
        backgroundImage: 'none',
        borderRight: `1px solid ${theme.palette.divider}`,
      }),
      // Over the page (below md) the drawer is a sheet: the sidebar's 68% let the page read through it.
      modal: ({ theme }) => ({ '& .MuiDrawer-paper': { backgroundColor: shell(theme).material.sheet } }),
    },
  },

  MuiPaper: {
    defaultProps: { elevation: 0 },
    styleOverrides: {
      root: { backgroundImage: 'none' },
      rounded: { borderRadius: radius.card },
      outlined: ({ theme }) => ({
        border: `1px solid ${theme.palette.divider}`,
        boxShadow: shell(theme).depth.resting,
      }),
    },
  },

  MuiCard: {
    defaultProps: { elevation: 0, variant: 'outlined' },
    styleOverrides: {
      root: ({ theme }) => ({
        borderRadius: radius.card,
        border: `1px solid ${theme.palette.divider}`,
        boxShadow: shell(theme).depth.resting,
      }),
    },
  },

  MuiCardContent: {
    styleOverrides: {
      root: { padding: 20, '&:last-child': { paddingBottom: 20 } },
    },
  },

  MuiButton: {
    defaultProps: { disableElevation: true },
    styleOverrides: {
      root: {
        borderRadius: radius.control,
        paddingInline: 16,
        minHeight: 36,
        transition: `background-color .18s ${easing}, box-shadow .18s ${easing}, transform .18s ${easing}`,
        '&:active': { transform: 'scale(0.975)' },
        // Touch: 44px tall (rule 9), small buttons included.
        '@media (pointer: coarse)': { minHeight: 44 },
      },
      sizeSmall: { minHeight: 30, paddingInline: 12, fontSize: '0.8438rem', '@media (pointer: coarse)': { minHeight: 44 } },
      sizeLarge: { minHeight: 44, paddingInline: 22, fontSize: '1.0625rem' },
      contained: ({ theme }) => ({
        boxShadow: shell(theme).depth.resting,
      }),
      outlined: ({ theme }) => ({
        borderColor: theme.palette.divider,
        color: theme.palette.text.primary,
        '&:hover': {
          borderColor: theme.palette.mode === 'dark' ? neutral[600] : neutral[300],
          backgroundColor: theme.palette.action.hover,
        },
      }),
      text: ({ theme }) => ({
        color: theme.palette.text.primary,
        '&:hover': { backgroundColor: theme.palette.action.hover },
        // MUI 9 has no textPrimary class: a primary text button is text plus colorPrimary.
        [`&.${buttonClasses.colorPrimary}`]: { color: theme.palette.primary.main },
      }),
    },
  },

  MuiIconButton: {
    styleOverrides: {
      root: {
        borderRadius: radius.control,
        transition: `background-color .18s ${easing}, transform .18s ${easing}`,
        '&:active': { transform: 'scale(0.94)' },
        // Touch: a 44px hit area. A size,
        // not padding: 10px around a 18–20px icon came to 38–40px.
        '@media (pointer: coarse)': { padding: 10, minWidth: 44, minHeight: 44 },
      },
      sizeSmall: { '@media (pointer: coarse)': { padding: 10, minWidth: 44, minHeight: 44 } },
    },
  },

  MuiToggleButton: {
    styleOverrides: {
      root: ({ theme }) => ({
        borderRadius: radius.control,
        border: `1px solid ${theme.palette.divider}`,
        textTransform: 'none',
        fontWeight: 600,
      }),
    },
  },

  MuiListItemButton: {
    styleOverrides: {
      root: ({ theme }) => ({
        borderRadius: radius.control,
        marginInline: 8,
        width: 'auto',
        minHeight: 38,
        '@media (pointer: coarse)': { minHeight: 44 },
        transition: `background-color .16s ${easing}`,
        '&.Mui-selected': {
          backgroundColor: theme.palette.action.selected,
          '&:hover': { backgroundColor: theme.palette.action.selected },
        },
      }),
    },
  },

  MuiListItemIcon: {
    styleOverrides: { root: { minWidth: 34, color: 'inherit' } },
  },

  MuiChip: {
    styleOverrides: {
      root: { borderRadius: radius.pill, fontWeight: 600, letterSpacing: '-0.004em' },
      sizeSmall: { height: 22, fontSize: '0.75rem' },
      outlined: ({ theme }) => ({ borderColor: theme.palette.divider }),
    },
  },

  MuiDivider: {
    styleOverrides: { root: ({ theme }) => ({ borderColor: theme.palette.divider }) },
  },

  MuiTooltip: {
    defaultProps: { arrow: false, enterDelay: 400 },
    styleOverrides: {
      tooltip: ({ theme }) => ({
        borderRadius: 8,
        paddingInline: 10,
        paddingBlock: 6,
        fontSize: '0.75rem',
        fontWeight: 500,
        backgroundColor: theme.palette.mode === 'dark' ? neutral[700] : alpha(neutral[900], 0.92),
        backdropFilter: blur,
      }),
    },
  },

  // The toast: the same dark pill as a tooltip, in both modes, so it reads as system feedback
  // and never as page content.
  MuiSnackbarContent: {
    styleOverrides: {
      root: ({ theme }) => ({
        minWidth: 0,
        borderRadius: radius.card,
        padding: '6px 8px 6px 16px',
        backgroundColor: theme.palette.mode === 'dark' ? neutral[700] : alpha(neutral[900], 0.94),
        color: neutral[50],
        backdropFilter: blur,
        boxShadow: shell(theme).depth.overlay,
        fontSize: '0.8438rem',
        fontWeight: 500,
      }),
      message: { padding: '8px 0' },
    },
  },

  // A compact macOS-style menu: 14px rows on an 8px radius, a symbol before each label where the
  // menu provides one (ListItemIcon), groups split by an inset hairline.
  MuiMenu: {
    defaultProps: {
      // A menu is a light popup: MUI's scroll lock would hide the page scrollbar and pad the body
      // by a measured (rounded) width, which jiggles the table at fractional zoom / DPR.
      disableScrollLock: true,
      slotProps: { paper: { elevation: 0 } },
      transitionDuration: 140,
    },
    styleOverrides: {
      paper: ({ theme }) => ({
        borderRadius: 12,
        marginTop: 6,
        minWidth: 200,
        border: `1px solid ${theme.palette.divider}`,
        backgroundColor: shell(theme).material.popover,
        backdropFilter: blur,
        WebkitBackdropFilter: blur,
        boxShadow: shell(theme).depth.overlay,
      }),
      list: ({ theme }) => ({
        paddingBlock: 5,
        '& .MuiDivider-root': { marginBlock: 5, marginInline: 12, borderColor: theme.palette.divider },
      }),
    },
  },

  MuiMenuItem: {
    styleOverrides: {
      root: ({ theme }) => ({
        borderRadius: 7,
        marginInline: 5,
        minHeight: 30,
        paddingBlock: 4,
        paddingInline: 10,
        '@media (pointer: coarse)': { minHeight: 44 },
        fontSize: '0.875rem',
        transition: `background-color .12s ${easing}`,
        '& .MuiListItemIcon-root': {
          minWidth: 28,
          color: theme.palette.text.secondary,
          '& .MuiSvgIcon-root': { fontSize: '1.125rem' },
        },
      }),
    },
  },

  MuiPopover: {
    defaultProps: { disableScrollLock: true },
    styleOverrides: {
      paper: ({ theme }) => ({
        borderRadius: 14,
        border: `1px solid ${theme.palette.divider}`,
        boxShadow: shell(theme).depth.overlay,
      }),
    },
  },

  MuiDialog: {
    styleOverrides: {
      paper: ({ theme }) => ({
        borderRadius: radius.sheet,
        border: `1px solid ${theme.palette.divider}`,
        boxShadow: shell(theme).depth.overlay,
      }),
    },
  },

  MuiDialogTitle: {
    styleOverrides: { root: { fontSize: '1.0625rem', fontWeight: 650, paddingBottom: 8 } },
  },

  MuiDialogActions: {
    styleOverrides: { root: { padding: 20, paddingTop: 12, gap: 8 } },
  },

  // iOS zooms the page into any field under 16px when it takes focus, and does not zoom back.
  MuiInputBase: {
    styleOverrides: {
      input: { '@media (pointer: coarse)': { fontSize: 16 } },
    },
  },

  MuiOutlinedInput: {
    styleOverrides: {
      root: ({ theme }) => ({
        borderRadius: radius.control,
        backgroundColor: fieldFill(theme),
        '& .MuiOutlinedInput-notchedOutline': { borderColor: theme.palette.divider },
        '&:hover .MuiOutlinedInput-notchedOutline': {
          borderColor: theme.palette.mode === 'dark' ? neutral[600] : neutral[300],
        },
        '&.Mui-focused .MuiOutlinedInput-notchedOutline': {
          borderWidth: 1,
          borderColor: theme.app.data.focus,
        },
        '&.Mui-focused': { boxShadow: `0 0 0 3px ${theme.palette.action.focus}` },
        // An invalid field keeps its red edge while focused: focus is when the error is being read.
        '&.Mui-error .MuiOutlinedInput-notchedOutline, &.Mui-error:hover .MuiOutlinedInput-notchedOutline': {
          borderColor: theme.palette.error.main,
        },
      }),
      input: { paddingBlock: 10 },
    },
  },

  // Autocomplete keeps its own padding on top of the input's, so a medium one stood 52px tall next
  // to 40px text fields. Same height as a text field; chips small so a filled field keeps it.
  MuiAutocomplete: {
    defaultProps: { slotProps: { chip: { size: 'small' } } },
    styleOverrides: {
      root: {
        '& .MuiOutlinedInput-root:not(.MuiInputBase-sizeSmall)': { paddingBlock: 5 },
        '& .MuiOutlinedInput-root:not(.MuiInputBase-sizeSmall) .MuiAutocomplete-input': { paddingBlock: 5 },
      },
    },
  },

  // A floating label sits on the field's top edge. The notch only cuts the border; the focus halo
  // (a box-shadow round the whole field) ran straight through the label. The label carries the
  // surfaces behind it, opaque: card above the edge, card plus the field's fill below it (they
  // differ in dark mode).
  MuiInputLabel: {
    styleOverrides: {
      root: { fontSize: '0.9375rem' },
      outlined: ({ theme }) => ({
        '&.MuiInputLabel-shrink': {
          paddingInline: 4,
          marginLeft: -4,
          borderRadius: 4,
          background: `linear-gradient(${theme.palette.background.paper} 50%, transparent 50%), linear-gradient(${fieldFill(theme)}, ${fieldFill(theme)}) ${theme.palette.background.paper}`,
        },
      }),
    },
  },

  MuiTableHead: {
    styleOverrides: {
      root: ({ theme }) => ({ backgroundColor: tableHeadFill(theme) }),
    },
  },

  MuiTableCell: {
    styleOverrides: {
      root: ({ theme }) => ({
        borderColor: theme.palette.divider,
        paddingBlock: 10,
      }),
      head: ({ theme }) => ({
        fontSize: '0.75rem',
        fontWeight: 650,
        letterSpacing: '0.02em',
        textTransform: 'uppercase',
        color: theme.palette.text.secondary,
      }),
    },
  },

  MuiTableRow: {
    styleOverrides: {
      root: ({ theme }) => ({
        transition: `background-color .14s ${easing}`,
        '&:last-of-type td': { borderBottom: 0 },
        '&.MuiTableRow-hover:hover': { backgroundColor: theme.palette.action.hover },
      }),
    },
  },

  MuiLinearProgress: {
    styleOverrides: {
      root: ({ theme }) => ({
        height: 6,
        borderRadius: 999,
        backgroundColor: theme.palette.mode === 'dark' ? alpha(neutral[0], 0.10) : neutral[150],
      }),
      bar: { borderRadius: 999 },
    },
  },

  // The iOS switch, drawn at two macOS-like sizes: medium (40 x 24) for a settings row, small
  // (32 x 20) beside caption text. Every size states its full geometry here: MUI's own small
  // variant sets thumb, padding and travel with a more specific selector, and mixed with ours it
  // left the thumb off-centre and travelling short. Inset is the same on every side (2px), so the
  // thumb sits symmetrically in both states: travel = width - thumb - 2 x inset.
  MuiSwitch: {
    styleOverrides: {
      root: ({ theme }) => ({
        ...switchGeometry(switchSizes.medium),
        '&.MuiSwitch-sizeSmall': switchGeometry(switchSizes.small),
        borderRadius: radius.pill,
        // The focus ring goes round the whole switch, not round the thumb.
        '&:has(.Mui-focusVisible)': { outline: `2px solid ${theme.app.data.focus}`, outlineOffset: 2 },
        '& .MuiSwitch-switchBase.Mui-focusVisible': { outline: 'none' },
      }),
      switchBase: ({ theme }) => ({
        color: neutral[0],
        transition: `transform .2s ${easing}`,
        '&:hover': { backgroundColor: 'transparent' },
        '&.Mui-checked': {
          // Ink track in both modes: in dark mode it is near-white, so the thumb turns dark.
          color: theme.palette.mode === 'dark' ? neutral[900] : neutral[0],
          '&:hover': { backgroundColor: 'transparent' },
          '& + .MuiSwitch-track': { opacity: 1, backgroundColor: theme.palette.primary.main },
        },
        '&.Mui-disabled': { color: neutral[0] },
        '&.Mui-disabled + .MuiSwitch-track': { opacity: 0.5 },
      }),
      thumb: {
        boxShadow: '0 1px 2px rgba(0, 0, 0, 0.16), 0 2px 6px rgba(0, 0, 0, 0.12)',
      },
      track: ({ theme }) => ({
        borderRadius: radius.pill,
        opacity: 1,
        backgroundColor: theme.palette.mode === 'dark' ? neutral[700] : neutral[300],
        transition: `background-color .2s ${easing}`,
      }),
    },
  },

  // The switch is drawn without padding (iOS shape), so its label needs its own gap; without it
  // the text touched the track. A label placed before the switch gets the gap on the other side.
  MuiFormControlLabel: {
    styleOverrides: {
      root: {
        '& .MuiSwitch-root': { marginRight: 12 },
        '&.MuiFormControlLabel-labelPlacementStart .MuiSwitch-root': { marginRight: 0, marginLeft: 10 },
      },
    },
  },

  MuiTabs: {
    styleOverrides: {
      root: { minHeight: 40 },
      indicator: { height: 2, borderRadius: 2 },
    },
  },

  MuiTab: {
    styleOverrides: {
      root: { minHeight: 40, textTransform: 'none', fontWeight: 600, fontSize: '0.9375rem' },
    },
  },

  MuiAlert: {
    styleOverrides: {
      root: { borderRadius: radius.control, fontSize: '0.9375rem' },
    },
  },

  MuiAvatar: {
    styleOverrides: {
      root: ({ theme }) => ({
        fontWeight: 600,
        border: `1px solid ${theme.palette.divider}`,
      }),
      // Initials on a quiet fill: neutral[700] on neutral[200] is 7.4:1, neutral[100] on neutral[700] 8.9:1.
      colorDefault: ({ theme }) => ({
        backgroundColor: theme.palette.mode === 'dark' ? neutral[700] : neutral[200],
        color: theme.palette.mode === 'dark' ? neutral[100] : neutral[700],
      }),
    },
  },

  MuiBackdrop: {
    styleOverrides: {
      // Dims behind a dialog. No blur: content is never blurred (principles, rule 7), and the
      // invisible backdrop behind a popover or menu must not touch the page at all.
      root: { backgroundColor: 'rgba(0, 0, 0, 0.32)', '&.MuiBackdrop-invisible': { backgroundColor: 'transparent' } },
    },
  },
};
