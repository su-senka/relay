import { useId, useMemo, useState, type KeyboardEvent } from 'react';
import { Box, Typography, useTheme } from '@mui/material';
import { useMeasuredWidth } from '../hooks/useMeasuredWidth';
import { visuallyHidden } from '../lib/a11y';
import { remScale } from '../lib/remScale';

const MONTH_LABELS = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];

const HEIGHT = 148;
const PAD = { top: 14, right: 12, bottom: 24, left: 32 };
const LABEL_SIZE = '0.75rem';

/** The reader's root font size relative to the 16px default; chart geometry scales with it. */
/**
 * Completed tasks over the months, optionally with created tasks as a second line (the dashboard).
 * One series: one hue, no legend. Two: Completed green with its area wash, Created a plain
 * ink line, a legend above, both values in the tooltip and the table. The SVG is drawn at measured pixel width rather than stretched from a
 * viewBox, which keeps the 2px stroke 2px and the month labels unsqueezed.
 *
 * Label size is in rem and the padding and height scale with the root font size, so the chart
 * follows the browser's text-size setting like the rest of the page. The plot takes keyboard
 * focus: arrow keys move through the months and show the same tooltip the pointer does.
 */
export interface TrendPoint {
  month: number;
  completed: number;
  /** Tasks created that month: given on every point, it draws the second, "Created" line. */
  created?: number;
  /** Replaces the month name, e.g. to add the year where a window crosses New Year. */
  label?: string;
}

export function TrendChart({ data }: { data: TrendPoint[] }) {
  const theme = useTheme();
  const gradientId = useId();
  const [hover, setHover] = useState<number | null>(null);
  const [ref, width] = useMeasuredWidth<HTMLDivElement>();
  const k = useMemo(remScale, [width]);

  const height = HEIGHT * k;
  const pad = {
    top: PAD.top * k,
    right: PAD.right * k,
    bottom: PAD.bottom * k,
    left: PAD.left * k,
  };
  const plotW = Math.max(120, width - pad.left - pad.right);
  const plotH = height - pad.top - pad.bottom;

  const values = data.map((d) => d.completed);
  const twoSeries = data.length > 0 && data.every((d) => d.created !== undefined);
  const createdValues = twoSeries ? data.map((d) => d.created ?? 0) : [];
  const rawMax = Math.max(1, ...values, ...createdValues);
  const step = Math.max(1, Math.ceil(rawMax / 2));
  const yMax = step * 2;

  const n = data.length;
  const x = (i: number) => pad.left + (n <= 1 ? plotW / 2 : (i / (n - 1)) * plotW);
  const y = (v: number) => pad.top + plotH - (v / yMax) * plotH;
  const baseline = pad.top + plotH;

  const linePath = data.map((d, i) => `${i === 0 ? 'M' : 'L'} ${x(i)} ${y(d.completed)}`).join(' ');
  const areaPath = n > 0 ? `${linePath} L ${x(n - 1)} ${baseline} L ${x(0)} ${baseline} Z` : '';
  const createdPath = createdValues.map((v, i) => `${i === 0 ? 'M' : 'L'} ${x(i)} ${y(v)}`).join(' ');

  // The series counts completed tasks, so it wears the Completed hue.
  const hue = theme.app.data.done;
  // Created is not a state: an ink line, kept apart from the green (tokens.ts, `created`).
  const createdHue = theme.app.data.created;
  const grid = theme.palette.divider;
  const axisInk = theme.palette.text.secondary;
  const surface = theme.palette.background.paper;
  const total = values.reduce((a, b) => a + b, 0);
  const createdTotal = createdValues.reduce((a, b) => a + b, 0);
  const band = n <= 1 ? plotW : plotW / (n - 1);
  const last = n - 1;
  // A month label needs ~30px at default text; show every nth so labels never touch at any size.
  const labelOf = (d: TrendPoint) => d.label ?? MONTH_LABELS[d.month - 1];
  const labelEvery = Math.max(1, Math.ceil((30 * k) / band));

  const onKeyDown = (e: KeyboardEvent<SVGSVGElement>) => {
    if (n === 0) return;
    const at = hover ?? last;
    const next =
      e.key === 'ArrowRight' ? Math.min(last, at + 1)
      : e.key === 'ArrowLeft' ? Math.max(0, at - 1)
      : e.key === 'Home' ? 0
      : e.key === 'End' ? last
      : null;
    if (next === null) return;
    e.preventDefault();
    setHover(next);
  };

  return (
    <Box
      ref={ref}
      sx={{
        position: 'relative',
        width: '100%',
        '& svg:focus-visible': {
          outline: (t) => `2px solid ${t.app.data.focus}`,
          outlineOffset: 4,
          borderRadius: '4px',
        },
      }}
    >
      {twoSeries && (
        <Box component="ul" aria-hidden sx={{ display: 'flex', gap: 2, listStyle: 'none', m: 0, mb: 1.5, p: 0 }}>
          {[
            { label: 'Completed', color: hue },
            { label: 'Created', color: createdHue },
          ].map((s) => (
            <Box component="li" key={s.label} sx={{ display: 'flex', alignItems: 'center', gap: 0.75 }}>
              <Box sx={{ width: '1rem', height: '0.125rem', borderRadius: '1px', bgcolor: s.color }} />
              <Typography variant="caption" sx={{
                color: 'text.secondary'
              }}>
                {s.label}
              </Typography>
            </Box>
          ))}
        </Box>
      )}
      <svg
        width={width}
        height={height}
        role="img"
        aria-label={
          twoSeries
            ? `Completed and created tasks by month, ${total} completed, ${createdTotal} created`
            : `Completed tasks by month, ${total} in all`
        }
        style={{ display: 'block', overflow: 'visible' }}
        tabIndex={0}
        onKeyDown={onKeyDown}
        onBlur={() => setHover(null)}
        onMouseLeave={() => setHover(null)}
      >
        <defs>
          <linearGradient id={gradientId} x1="0" y1="0" x2="0" y2="1">
            <stop offset="0%" stopColor={hue} stopOpacity={0.16} />
            <stop offset="100%" stopColor={hue} stopOpacity={0.01} />
          </linearGradient>
        </defs>

        {[0, yMax / 2, yMax].map((v) => (
          <g key={v}>
            <line x1={pad.left} y1={y(v)} x2={pad.left + plotW} y2={y(v)} stroke={grid} strokeWidth={1} />
            <text
              x={pad.left - 8 * k}
              y={y(v)}
              dominantBaseline="central"
              textAnchor="end"
              fill={axisInk}
              style={{ fontSize: LABEL_SIZE, fontVariantNumeric: 'tabular-nums' }}
            >
              {v}
            </text>
          </g>
        ))}

        {data.map((d, i) =>
          i % labelEvery === 0 || hover === i ? (
            <text
              key={i}
              x={x(i)}
              y={height - 6 * k}
              textAnchor="middle"
              fill={hover === i ? theme.palette.text.primary : axisInk}
              fontWeight={hover === i ? 600 : 400}
              style={{ fontSize: LABEL_SIZE }}
            >
              {labelOf(d)}
            </text>
          ) : null,
        )}

        <path d={areaPath} fill={`url(#${gradientId})`} />
        {twoSeries && (
          <path
            d={createdPath}
            fill="none"
            stroke={createdHue}
            strokeWidth={2}
            strokeLinejoin="round"
            strokeLinecap="round"
          />
        )}
        <path
          d={linePath}
          fill="none"
          stroke={hue}
          strokeWidth={2}
          strokeLinejoin="round"
          strokeLinecap="round"
        />

        {hover !== null && (
          <line
            x1={x(hover)}
            y1={pad.top}
            x2={x(hover)}
            y2={baseline}
            stroke={grid}
            strokeWidth={1}
          />
        )}

        {twoSeries && (
          <circle cx={x(last)} cy={y(createdValues[last])} r={4.5} fill={createdHue} stroke={surface} strokeWidth={2} />
        )}
        {twoSeries && hover !== null && hover !== last && (
          <circle cx={x(hover)} cy={y(createdValues[hover])} r={4.5} fill={createdHue} stroke={surface} strokeWidth={2} />
        )}

        {n > 0 && (
          <circle
            cx={x(last)}
            cy={y(data[last].completed)}
            r={4.5}
            fill={hue}
            stroke={surface}
            strokeWidth={2}
          />
        )}

        {hover !== null && hover !== last && (
          <circle
            cx={x(hover)}
            cy={y(data[hover].completed)}
            r={4.5}
            fill={hue}
            stroke={surface}
            strokeWidth={2}
          />
        )}

        {data.map((_, i) => (
          <rect
            key={i}
            x={x(i) - band / 2}
            y={0}
            width={band}
            height={height}
            fill="transparent"
            onMouseEnter={() => setHover(i)}
          />
        ))}
      </svg>

      {hover !== null && (
        <Box
          sx={{
            position: 'absolute',
            top: 0,
            left: Math.min(Math.max(x(hover), 48), Math.max(width - 48, 48)),
            transform: 'translate(-50%, -100%)',
            px: 1.25,
            py: 0.75,
            bgcolor: 'background.paper',
            border: 1,
            borderColor: 'divider',
            borderRadius: 2,
            boxShadow: (t) => t.app.elevation.raised,
            pointerEvents: 'none',
            whiteSpace: 'nowrap',
          }}
        >
          <Typography variant="caption" component="div" sx={{
            color: 'text.secondary'
          }}>
            {labelOf(data[hover])}
          </Typography>
          <Typography variant="body2" sx={{ fontWeight: 650 }}>
            {data[hover].completed} completed
          </Typography>
          {twoSeries && (
            <Typography variant="body2" sx={{ fontWeight: 650 }}>
              {createdValues[hover]} vzniklo
            </Typography>
          )}
        </Box>
      )}

      {/* The shared visually-hidden box around the table: a table ignores width: 1px and grows to its
          content, which pushed a phone layout 1px sideways at large text. */}
      <Box sx={{ ...visuallyHidden, top: 0, left: 0 }}>
        <table>
          <caption>{twoSeries ? 'Completed and created tasks by month' : 'Completed tasks by month'}</caption>
          {twoSeries && (
            <thead>
              <tr>
                <th scope="col">Month</th>
                <th scope="col">Completed</th>
                <th scope="col">Created</th>
              </tr>
            </thead>
          )}
          <tbody>
            {data.map((d, i) => (
              <tr key={i}>
                <th scope="row">{labelOf(d)}</th>
                <td>{d.completed}</td>
                {twoSeries && <td>{createdValues[i]}</td>}
              </tr>
            ))}
          </tbody>
        </table>
      </Box>
    </Box>
  );
}
