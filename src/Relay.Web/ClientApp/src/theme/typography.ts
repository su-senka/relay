import type { TypographyVariantsOptions } from '@mui/material/styles';

/**
 * San Francisco where it exists, Inter as the shipped fallback so the metrics stay
 * close. Display sizes carry negative tracking; body sizes do not.
 */
const sans = [
  '-apple-system',
  'BlinkMacSystemFont',
  '"SF Pro Text"',
  '"SF Pro Display"',
  '"Inter"',
  '"Segoe UI"',
  'Roboto',
  'Helvetica',
  'Arial',
  'sans-serif',
].join(',');

export const typography: TypographyVariantsOptions = {
  fontFamily: sans,
  h1: { fontSize: '2.125rem', fontWeight: 700, letterSpacing: '-0.022em', lineHeight: 1.15 },
  h2: { fontSize: '1.75rem', fontWeight: 700, letterSpacing: '-0.021em', lineHeight: 1.2 },
  h3: { fontSize: '1.5rem', fontWeight: 650, letterSpacing: '-0.019em', lineHeight: 1.22 },
  h4: { fontSize: '1.25rem', fontWeight: 650, letterSpacing: '-0.016em', lineHeight: 1.3 },
  h5: { fontSize: '1.0625rem', fontWeight: 650, letterSpacing: '-0.012em', lineHeight: 1.35 },
  h6: { fontSize: '0.9375rem', fontWeight: 650, letterSpacing: '-0.008em', lineHeight: 1.4 },
  subtitle1: { fontSize: '0.9375rem', fontWeight: 600, letterSpacing: '-0.008em', lineHeight: 1.4 },
  subtitle2: { fontSize: '0.8125rem', fontWeight: 600, letterSpacing: 0, lineHeight: 1.4 },
  body1: { fontSize: '0.9375rem', lineHeight: 1.47, letterSpacing: '-0.004em' },
  body2: { fontSize: '0.8438rem', lineHeight: 1.45, letterSpacing: 0 },
  caption: { fontSize: '0.75rem', lineHeight: 1.35, letterSpacing: '0.004em' },
  // Display numerals: `metric` for a figure in a row of peers, `metricLead` for the one figure a
  // view leads with. Tabular so a count that changes does not shift its neighbours.
  metric: {
    fontSize: '2rem',
    fontWeight: 650,
    letterSpacing: '-0.022em',
    lineHeight: 1.05,
    fontVariantNumeric: 'tabular-nums',
  },
  metricLead: {
    fontSize: '3rem',
    fontWeight: 700,
    letterSpacing: '-0.028em',
    lineHeight: 1,
    fontVariantNumeric: 'tabular-nums',
  },
  overline: {
    fontSize: '0.75rem',
    fontWeight: 650,
    letterSpacing: '0.06em',
    textTransform: 'uppercase',
    lineHeight: 1.3,
  },
  button: { fontSize: '0.9375rem', fontWeight: 600, letterSpacing: '-0.008em', textTransform: 'none' },
};
