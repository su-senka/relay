/**
 * The raw material of the interface: one neutral ramp, a validated data palette, and the
 * geometry/material constants everything else is assembled from.
 *
 * The 60/30/10 split is held here rather than in each component:
 *   60 - neutral canvas and card surfaces (`neutral` 0-150 light, 900-950 dark)
 *   30 - structural ink: type, hairlines, quiet controls (`neutral` 200-700)
 *   10 - ink as the accent (primary button, active nav item, app mark) and the status hues,
 *        which appear only as small marks beside a label.
 *
 * There is no brand hue: green means Completed, blue
 * Ongoing, and so on, so no hue may also mean "this is the app" or "this is the action".
 */

/** True greys: the same lightness steps as before, without the old green trace. */
export const neutral = {
  0: '#FFFFFF',
  50: '#F8F8F8',
  100: '#F1F1F1',
  150: '#E9E9E9',
  200: '#DEDEDE',
  300: '#C8C8C8',
  400: '#9F9F9F',
  500: '#777777',
  600: '#5E5E5E',
  700: '#464646',
  800: '#2F2F2F',
  850: '#262626',
  900: '#1C1C1C',
  950: '#0F0F0F',
} as const;

/**
 * Status hues, one per state everywhere: Ongoing blue (`info`), Completed green (`done`),
 * Overdue red (`danger`), Due soon amber-orange (`approaching`), In review violet
 * (`review`), Canceled grey (`mutedMark`).
 *
 * The five chromatic steps share one OKLCH lightness per mode (0.515 light, 0.785 dark) and
 * differ by hue only, so they read as a set and none shouts. Each clears WCAG 4.5:1 as text on
 * card and canvas in both modes (light 4.7-6.1, dark 7.7-10.2) and APCA |Lc| >= 60 on the card
 * (light 76-80, dark 61-66). `designSystem.test.tsx` recomputes the WCAG ratios.
 *
 * `focus` is the keyboard ring: a brighter, more saturated blue than Ongoing (1.5:1 apart) and
 * drawn as an offset outline, never as a fill, so the two cannot be confused. 3:1 on card and
 * canvas in both modes.
 *
 * `warning` is MUI's alert slot (a caution that is not a state); it borrows the approaching hue.
 * `success` is MUI's alert slot too, and is the Completed green. `accent` is ink.
 *
 * `created` is the "Created" line of the dashboard trend: ink, since created is not a
 * state, and not the Canceled grey (the user's call). Apart from the Completed green by OKLab ΔE 31.5
 * light / 23.2 dark (CVD ≥ 18, checked with the dataviz validator); well over 3:1 as a mark.
 *
 * `mutedMark` is the Canceled grey for dots and bars alike (4.5:1 light, 6.4:1 dark). The paler
 * `muted` fill it replaced measured 1.7:1 and was dropped.
 */
export const dataPalette = {
  light: {
    accent: neutral[900],
    info: '#1D6AAE',
    review: '#764EAF',
    approaching: '#985402',
    warning: '#985402',
    danger: '#B5302C',
    done: '#1B7B3C',
    success: '#1B7B3C',
    mutedMark: neutral[500],
    created: neutral[900],
    focus: '#4181FF',
  },
  dark: {
    accent: neutral[50],
    info: '#80BEFE',
    review: '#C6A6FF',
    approaching: '#FAA254',
    warning: '#FAA254',
    danger: '#FF998E',
    done: '#77D08C',
    success: '#77D08C',
    mutedMark: neutral[400],
    created: neutral[50],
    focus: '#6096FE',
  },
} as const;

/** Corner geometry, in the continuous-curvature spirit: generous, and consistent per role. */
export const radius = {
  control: 10,
  card: 16,
  sheet: 20,
  pill: 999,
} as const;

/**
 * Shadows are wide and nearly colourless - depth comes from a hairline plus a soft
 * ambient pool, never from a dark drop shadow.
 */
export const elevation = {
  light: {
    hairline: 'rgba(0, 0, 0, 0.08)',
    resting: '0 1px 2px rgba(18, 18, 18, 0.04), 0 1px 3px rgba(18, 18, 18, 0.03)',
    raised: '0 2px 6px rgba(18, 18, 18, 0.05), 0 12px 32px rgba(18, 18, 18, 0.07)',
    overlay: '0 8px 20px rgba(18, 18, 18, 0.10), 0 32px 64px rgba(18, 18, 18, 0.14)',
  },
  dark: {
    hairline: 'rgba(255, 255, 255, 0.10)',
    resting: '0 1px 2px rgba(0, 0, 0, 0.40)',
    raised: '0 2px 6px rgba(0, 0, 0, 0.44), 0 12px 32px rgba(0, 0, 0, 0.38)',
    overlay: '0 8px 20px rgba(0, 0, 0, 0.52), 0 32px 64px rgba(0, 0, 0, 0.48)',
  },
} as const;

/** Translucent chrome: bars and sidebars let the content beneath tint them. */
export const materials = {
  light: {
    chrome: 'rgba(248, 248, 248, 0.72)',
    sidebar: 'rgba(241, 241, 241, 0.68)',
    popover: 'rgba(255, 255, 255, 0.80)',
    /** The drawer over the page on a phone or tablet: a sheet, nearly opaque, so the page under it does not read through. */
    sheet: 'rgba(244, 244, 244, 0.94)',
  },
  dark: {
    chrome: 'rgba(24, 24, 24, 0.72)',
    sidebar: 'rgba(22, 22, 22, 0.68)',
    popover: 'rgba(38, 38, 38, 0.80)',
    sheet: 'rgba(26, 26, 26, 0.94)',
  },
} as const;

export const blur = 'saturate(180%) blur(20px)';

/** One easing for everything, so motion across the app feels like a single hand. */
export const easing = 'cubic-bezier(0.32, 0.72, 0, 1)';

/**
 * The activity calendar's four steps, more is darker (lighter in dark mode), plus the empty day.
 * Ink only: hue means a state here, and a busy day is not one. Validated as an ordinal ramp
 * (dataviz validate_palette.js --ordinal): one hue, monotone, the lightest step 2.6:1 on the card.
 */
export const activityRamp = {
  light: { empty: neutral[150], steps: [neutral[400], neutral[500], neutral[700], neutral[900]] },
  dark: { empty: neutral[800], steps: [neutral[600], neutral[400], neutral[300], neutral[100]] },
} as const;

/**
 * A damped spring sampled into a CSS `linear()` curve: settles in the duration it is given, with
 * a small overshoot (about 5%). Written here, not copied, so a transition can bounce without a
 * JavaScript animation library.
 */
function springCurve(damping = 0.68, points = 40): string {
  const omega = 6.2 / damping;
  const omegaD = omega * Math.sqrt(1 - damping * damping);
  const stops = Array.from({ length: points + 1 }, (_, i) => {
    const t = i / points;
    const decay = Math.exp(-damping * omega * t);
    const x = 1 - decay * (Math.cos(omegaD * t) + ((damping * omega) / omegaD) * Math.sin(omegaD * t));
    return i === points ? '1' : x.toFixed(4);
  });
  return `linear(${stops.join(', ')})`;
}

/**
 * Micro-interactions (badge, pin, changing figures, toast, segmented pill, skeleton reveal, shake,
 * the pinned stack). These carry transitions.dev's tuning: their own curves, and some run past the
 * 300ms ceiling because the overshoot needs the time. Everything else keeps `easing`. Durations in ms.
 */
export const motion = {
  curve: {
    /** Fast out, long settle: slides, fills, figures, the segmented pill, toasts. */
    settle: 'cubic-bezier(0.22, 1, 0.36, 1)',
    /** A pop that overshoots a little (the badge). */
    pop: 'cubic-bezier(0.34, 1.36, 0.64, 1)',
    /** A pop that overshoots more (the pin). */
    popStrong: 'cubic-bezier(0.34, 1.96, 0.64, 1)',
    /** Leaving: no overshoot, gone quickly. */
    exit: 'cubic-bezier(0.4, 0, 0.2, 1)',
    /** The pinned stack fanning out and folding back. */
    spring: springCurve(),
  },
  duration: {
    badgeSlide: 260,
    badgePop: 500,
    badgeFade: 400,
    badgeExit: 180,
    pinFill: 150,
    pinPop: 350,
    particles: 600,
    figure: 455,
    segment: 250,
    toastIn: 350,
    toastOut: 250,
    reveal: 400,
    shake: 280,
    stack: 560,
  },
  /**
   * `ScrollFeed`: how a row looks at the very edge of the box as it scrolls in or out (it reaches
   * its full self once inside), and how deep the edge fades are. Driven by the scroll, not by time.
   */
  feed: { offset: 8, scale: 0.96, opacity: 0.35, fade: 24 },
} as const;
