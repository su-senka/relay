/**
 * Text for screen readers only. Pixel strings on purpose: in MUI `sx`, `width: 1` means 100%, which
 * made an earlier copy of this as wide as its container and pushed a phone layout sideways.
 */
export const visuallyHidden = {
  position: 'absolute',
  width: '1px',
  height: '1px',
  margin: '-1px',
  padding: 0,
  border: 0,
  overflow: 'hidden',
  clip: 'rect(0 0 0 0)',
  whiteSpace: 'nowrap',
} as const;
