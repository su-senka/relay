import { useCallback, useLayoutEffect, useRef, type KeyboardEvent, type ReactNode } from 'react';
import { alpha, Box, ButtonBase } from '@mui/material';

export interface Segment<T> {
  value: T;
  label: string;
  /** Shown after the label in secondary ink, tabular. */
  count?: number;
  /** Colors the count (e.g. danger for an overdue count above zero). */
  countColor?: string;
}

/**
 * Apple's segmented control: one rounded track, the chosen segment a raised pill. It is a radio
 * group: one tab stop, arrow keys move and choose, Home/End jump to the ends. On a narrow screen
 * the track scrolls sideways instead of wrapping; `wrap` lets a short set of choices (Appearance)
 * break onto a second line instead, so none of them hides off the edge. The pill is one element
 * that slides to the chosen segment (after transitions.dev "Tabs sliding"); it jumps without
 * travelling when it first appears and when the track resizes.
 */
export function SegmentedControl<T extends string | number | null>({
  value,
  segments,
  onChange,
  label,
  wrap = false,
}: {
  value: T;
  segments: Segment<T>[];
  onChange: (value: T) => void;
  label: string;
  wrap?: boolean;
}) {
  const refs = useRef<(HTMLButtonElement | null)[]>([]);
  const trackRef = useRef<HTMLDivElement>(null);
  const pillRef = useRef<HTMLSpanElement>(null);
  // -1 when the value is set elsewhere (e.g. a filter): nothing is highlighted, the first segment takes the tab stop.
  const index = segments.findIndex((s) => s.value === value);
  // Where the pill was last put, so a resize that leaves it in place doesn't cut a slide short.
  const placed = useRef<string | null>(null);

  // Which ends of a sideways-scrolling track have segments beyond them; the fades key off these.
  const markEdges = useCallback(() => {
    const track = trackRef.current;
    if (!track) return;
    track.toggleAttribute('data-more-before', track.scrollLeft > 1);
    track.toggleAttribute('data-more-after', track.scrollLeft + track.clientWidth < track.scrollWidth - 1);
  }, []);

  // Put the pill over the chosen segment: sliding when the choice changes, at once the first time
  // and whenever the track resizes (a segment's count changes width, the window narrows).
  useLayoutEffect(() => {
    const track = trackRef.current;
    const pill = pillRef.current;
    if (!track || !pill) return;
    const place = (animate: boolean) => {
      const target = index >= 0 ? refs.current[index] : null;
      if (!target) {
        pill.style.opacity = '0';
        placed.current = null;
        return;
      }
      const rect = `${target.offsetLeft},${target.offsetTop},${target.offsetWidth},${target.offsetHeight}`;
      if (rect === placed.current) return;
      const instant = !animate || placed.current === null;
      if (instant) pill.style.transition = 'none';
      pill.style.opacity = '1';
      pill.style.width = `${target.offsetWidth}px`;
      pill.style.height = `${target.offsetHeight}px`;
      pill.style.transform = `translate(${target.offsetLeft}px, ${target.offsetTop}px)`;
      if (instant) {
        void pill.offsetWidth;
        pill.style.transition = '';
      }
      placed.current = rect;
      // A track that scrolls sideways keeps the chosen segment in view (a phone opened on
      // "Overdue" showed "Po t…" at the edge). Only the track scrolls, never the page.
      const left = target.offsetLeft - track.scrollLeft;
      if (left < 0 || left + target.offsetWidth > track.clientWidth) {
        track.scrollLeft = target.offsetLeft - (track.clientWidth - target.offsetWidth) / 2;
      }
      markEdges();
    };
    place(true);
    if (typeof ResizeObserver === 'undefined') return;
    const observer = new ResizeObserver(() => place(false));
    observer.observe(track);
    return () => observer.disconnect();
  }, [index, segments.length, markEdges]);

  const move = (next: number) => {
    const i = (next + segments.length) % segments.length;
    onChange(segments[i].value);
    refs.current[i]?.focus();
  };

  const onKeyDown = (e: KeyboardEvent) => {
    const step: Record<string, () => void> = {
      ArrowRight: () => move(index + 1),
      ArrowDown: () => move(index + 1),
      ArrowLeft: () => move(index - 1),
      ArrowUp: () => move(index - 1),
      Home: () => move(0),
      End: () => move(segments.length - 1),
    };
    if (step[e.key]) {
      e.preventDefault();
      step[e.key]();
    }
  };

  return (
    <Box
      ref={trackRef}
      role="radiogroup"
      aria-label={label}
      onKeyDown={onKeyDown}
      onScroll={wrap ? undefined : markEdges}
      sx={{
        position: 'relative',
        display: 'inline-flex',
        maxWidth: '100%',
        flexWrap: wrap ? 'wrap' : 'nowrap',
        overflowX: wrap ? 'visible' : 'auto',
        scrollbarWidth: 'none',
        '&::-webkit-scrollbar': { display: 'none' },
        // The hidden scrollbar left no sign that more segments lie off the edge: that end fades.
        '--relay-fade-before': '0px',
        '--relay-fade-after': '0px',
        '&[data-more-before]': { '--relay-fade-before': '2rem' },
        '&[data-more-after]': { '--relay-fade-after': '2rem' },
        maskImage:
          'linear-gradient(to right, transparent, #000 var(--relay-fade-before), #000 calc(100% - var(--relay-fade-after)), transparent)',
        p: '3px',
        gap: '2px',
        borderRadius: (t) => `${t.app.radius.control}px`,
        bgcolor: 'action.hover',
      }}
    >
      {/* Light: a white pill on a grey track. Dark: a lighter pill, not a darker hole. */}
      <Box
        ref={pillRef}
        component="span"
        aria-hidden
        sx={(t) => ({
          position: 'absolute',
          top: 0,
          left: 0,
          opacity: 0,
          pointerEvents: 'none',
          borderRadius: `${t.app.radius.control - 3}px`,
          bgcolor: t.palette.mode === 'dark' ? alpha(t.palette.common.white, 0.14) : t.palette.background.paper,
          boxShadow: t.app.elevation.resting,
          transition: ['transform', 'width', 'height']
            .map((p) => `${p} ${t.app.motion.duration.segment}ms ${t.app.motion.curve.settle}`)
            .join(', '),
        })}
      />
      {segments.map((segment, i) => {
        const selected = i === index;
        return (
          <ButtonBase
            key={String(segment.value)}
            ref={(el) => {
              refs.current[i] = el;
            }}
            role="radio"
            aria-checked={selected}
            tabIndex={selected || (index === -1 && i === 0) ? 0 : -1}
            onClick={() => onChange(segment.value)}
            sx={{
              position: 'relative',
              flexShrink: 0,
              px: 1.5,
              minHeight: 30,
              // Touch: with the track's 3px rim, a 44px target (rule 9).
              '@media (pointer: coarse)': { minHeight: 38 },
              gap: 0.75,
              borderRadius: (t) => `${t.app.radius.control - 3}px`,
              typography: 'body2',
              fontWeight: selected ? 600 : 500,
              color: 'text.primary',
              whiteSpace: 'nowrap',
              bgcolor: 'transparent',
              transition: (t) => `background-color .16s ${t.app.easing}`,
              '&:hover': { bgcolor: (t) => (selected ? undefined : t.palette.action.hover) },
              '&.Mui-focusVisible': { outlineOffset: 0 },
            }}
          >
            {segment.label}
            {segment.count !== undefined && <Count value={segment.count} color={segment.countColor} />}
          </ButtonBase>
        );
      })}
    </Box>
  );
}

function Count({ value, color }: { value: number; color?: string }): ReactNode {
  return (
    <Box component="span" sx={{ color: color ?? 'text.secondary', fontVariantNumeric: 'tabular-nums', fontWeight: 500 }}>
      {value}
    </Box>
  );
}
