import { useLayoutEffect, useMemo, useRef, useState, type CSSProperties, type KeyboardEvent } from 'react';
import { Box, keyframes, Stack, Typography, useTheme } from '@mui/material';
import type { ActivityDay } from '../api/clients/people';
import { useMeasuredWidth } from '../hooks/useMeasuredWidth';
import { visuallyHidden } from '../lib/a11y';
import { plural } from '../lib/plural';
import { remScale } from '../lib/remScale';
import { activityRamp } from '../theme/tokens';

const MONTH_LABELS = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];
const MONTH_NAMES = ['January', 'February', 'March', 'April', 'May', 'June', 'July', 'August', 'September', 'October', 'November', 'December'];
/** Monday first; every other row named, as a printed calendar does. */
const WEEKDAY_LABELS = ['Mon', '', 'Wed', '', 'Fri', '', ''];
const LABEL_SIZE = '0.75rem';
const GAP = 3;
const CELL_MIN = 10;
const CELL_MAX = 16;

const dayFormat = new Intl.DateTimeFormat('en-GB', { weekday: 'short', day: 'numeric', month: 'numeric', year: 'numeric' });

// The squares fill in week by week the first time a year is drawn.
const fillIn = keyframes`
  from { opacity: 0; transform: scale(0.4); }
`;

interface Cell {
  date: Date;
  week: number;
  weekday: number;
  changes: number;
  comments: number;
  total: number;
  future: boolean;
}

const pad = (n: number) => String(n).padStart(2, '0');
const isoOf = (d: Date) => `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;

function buildCells(year: number, days: ActivityDay[], today: Date) {
  const byDate = new Map(days.map((d) => [d.date, d]));
  const offset = (new Date(year, 0, 1).getDay() + 6) % 7;
  const cells: Cell[] = [];
  for (let date = new Date(year, 0, 1); date.getFullYear() === year; date = new Date(year, date.getMonth(), date.getDate() + 1)) {
    const slot = cells.length + offset;
    const day = byDate.get(isoOf(date));
    const changes = day?.changes ?? 0;
    const comments = day?.comments ?? 0;
    cells.push({ date, week: Math.floor(slot / 7), weekday: slot % 7, changes, comments, total: changes + comments, future: date > today });
  }
  return cells;
}

function describe(cell: Cell) {
  if (cell.total === 0) return 'No activity';
  return [
    cell.changes > 0 && `${cell.changes} ${plural(cell.changes, ['change', 'changes'])}`,
    cell.comments > 0 && `${cell.comments} ${plural(cell.comments, ['comment', 'comments'])}`,
  ]
    .filter(Boolean)
    .join(' · ');
}

/**
 * A year of someone's activity as a calendar of squares, a week per column, Monday on top: the
 * darker a square, the more they did that day (saves and comments). Ink only, four steps scaled to
 * the busiest day, so it reads the same in any year. Squares are sized to the card, between 10 and
 * 16px; when even 10px squares don't fit (a phone, 200% text) the calendar scrolls sideways in its
 * own box, opened at today. One tab stop: arrows move by day (up/down) and week (left/right), and
 * show the tooltip the pointer does; a table of months is the screen reader's copy.
 */
export function ActivityCalendar({ year, days, label }: { year: number; days: ActivityDay[]; label: string }) {
  const theme = useTheme();
  const ramp = activityRamp[theme.palette.mode];
  const [measureRef, width] = useMeasuredWidth<HTMLDivElement>();
  const scrollRef = useRef<HTMLDivElement>(null);
  const [scrollLeft, setScrollLeft] = useState(0);
  const [active, setActive] = useState<number | null>(null);
  const k = useMemo(remScale, [width]);

  const today = useMemo(() => {
    const now = new Date();
    return new Date(now.getFullYear(), now.getMonth(), now.getDate());
  }, []);
  const cells = useMemo(() => buildCells(year, days, today), [year, days, today]);
  const weeks = cells[cells.length - 1].week + 1;
  const max = Math.max(0, ...cells.map((c) => c.total));
  const level = (total: number) => (total === 0 ? 0 : Math.min(4, Math.ceil((total / max) * 4)));
  const total = cells.reduce((sum, c) => sum + c.total, 0);
  const activeDays = cells.filter((c) => c.total > 0).length;
  const todayIndex = cells.findIndex((c) => c.date.getTime() === today.getTime());

  const labelW = Math.round(26 * k);
  const headH = Math.round(18 * k);
  const cell = Math.max(CELL_MIN, Math.min(CELL_MAX, Math.floor((width - labelW) / weeks) - GAP));
  const step = cell + GAP;
  const svgW = labelW + weeks * step;
  const svgH = headH + 7 * step;
  const xOf = (c: Cell) => labelW + c.week * step;
  const yOf = (c: Cell) => headH + c.weekday * step;

  // Open on today when the year does not fit: the recent weeks are the ones people look for.
  const openWeek = todayIndex >= 0 ? cells[todayIndex].week : 0;
  useLayoutEffect(() => {
    const box = scrollRef.current;
    if (!box || svgW <= box.clientWidth) return;
    box.scrollLeft = Math.max(0, labelW + (openWeek + 4) * step - box.clientWidth);
    setScrollLeft(box.scrollLeft);
  }, [svgW, labelW, step, openWeek]);

  const keepInView = (index: number) => {
    const box = scrollRef.current;
    if (!box) return;
    const x = xOf(cells[index]);
    if (x < box.scrollLeft + labelW) box.scrollLeft = x - labelW;
    else if (x + step > box.scrollLeft + box.clientWidth) box.scrollLeft = x + step - box.clientWidth;
  };

  const onKeyDown = (e: KeyboardEvent<SVGSVGElement>) => {
    const at = active ?? (todayIndex >= 0 ? todayIndex : cells.length - 1);
    const next =
      e.key === 'ArrowDown' ? at + 1
      : e.key === 'ArrowUp' ? at - 1
      : e.key === 'ArrowRight' ? at + 7
      : e.key === 'ArrowLeft' ? at - 7
      : e.key === 'Home' ? 0
      : e.key === 'End' ? cells.length - 1
      : null;
    if (next === null) return;
    e.preventDefault();
    const clamped = Math.max(0, Math.min(cells.length - 1, next));
    setActive(clamped);
    keepInView(clamped);
  };

  const months = MONTH_LABELS.map((name, m) => {
    const first = cells.find((c) => c.date.getMonth() === m)!;
    const inMonth = cells.filter((c) => c.date.getMonth() === m);
    return {
      name,
      fullName: MONTH_NAMES[m],
      // A month's label sits over its first full week, so two labels never share a column.
      week: first.weekday === 0 ? first.week : first.week + 1,
      changes: inMonth.reduce((s, c) => s + c.changes, 0),
      comments: inMonth.reduce((s, c) => s + c.comments, 0),
      days: inMonth.filter((c) => c.total > 0).length,
    };
  });

  const activeCell = active === null ? null : cells[active];
  const ink = theme.palette.text.secondary;

  return (
    <Box ref={measureRef} sx={{ position: 'relative', width: '100%' }}>
      <Box
        ref={scrollRef}
        onScroll={(e) => setScrollLeft(e.currentTarget.scrollLeft)}
        sx={{
          overflowX: svgW > width ? 'auto' : 'visible',
          // Room for the focus ring inside the scrolling box.
          p: '4px',
          m: '-4px',
          '& svg:focus-visible': { outline: (t) => `2px solid ${t.app.data.focus}`, outlineOffset: 2, borderRadius: '4px' },
        }}
      >
        <svg
          key={year}
          width={svgW}
          height={svgH}
          role="img"
          aria-label={`${label}: ${total} ${plural(total, ['entry', 'entries'])}, ${activeDays} active days`}
          style={{ display: 'block' }}
          tabIndex={0}
          onKeyDown={onKeyDown}
          onBlur={() => setActive(null)}
          onMouseLeave={() => setActive(null)}
        >
          {months.map((m) => (
            <text key={m.name} x={labelW + m.week * step} y={headH - 6} fill={ink} style={{ fontSize: LABEL_SIZE }}>
              {m.name}
            </text>
          ))}
          {WEEKDAY_LABELS.map((d, i) =>
            d ? (
              <text key={d} x={0} y={headH + i * step + cell - 1} fill={ink} style={{ fontSize: LABEL_SIZE }}>
                {d}
              </text>
            ) : null,
          )}
          <Box
            component="g"
            sx={(t) => ({
              '& rect': {
                transformBox: 'fill-box',
                transformOrigin: 'center',
                animation: `${fillIn} 300ms ${t.app.motion.curve.settle} both`,
                animationDelay: 'calc(var(--relay-week) * 10ms)',
              },
            })}
          >
            {cells.map((c, i) => {
              const lvl = level(c.total);
              return (
                <rect
                  key={i}
                  className="relay-motion"
                  x={xOf(c)}
                  y={yOf(c)}
                  width={cell}
                  height={cell}
                  rx={2}
                  fill={lvl === 0 ? ramp.empty : ramp.steps[lvl - 1]}
                  opacity={c.future ? 0.45 : 1}
                  stroke={active === i ? theme.palette.text.primary : 'none'}
                  strokeWidth={1.5}
                  style={{ '--relay-week': c.week } as CSSProperties}
                  onMouseEnter={() => setActive(i)}
                />
              );
            })}
          </Box>
        </svg>
      </Box>

      {activeCell && (
        <Box
          aria-hidden
          sx={{
            position: 'absolute',
            top: yOf(activeCell) - 6,
            left: Math.min(Math.max(xOf(activeCell) - scrollLeft + cell / 2, 70), Math.max(width - 70, 70)),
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
            zIndex: 1,
          }}
        >
          <Typography variant="caption" component="div" sx={{
            color: 'text.secondary'
          }}>
            {dayFormat.format(activeCell.date)}
          </Typography>
          <Typography variant="body2" sx={{ fontWeight: 650 }}>
            {describe(activeCell)}
          </Typography>
        </Box>
      )}

      <Stack
        direction="row"
        useFlexGap
        spacing={1.5}
        sx={{
          alignItems: 'center',
          justifyContent: 'space-between',
          flexWrap: 'wrap',
          mt: 1.5
        }}>
        <Typography variant="caption" sx={{
          color: 'text.secondary'
        }}>
          {activeDays} active days
        </Typography>
        <Stack direction="row" spacing={0.5} aria-hidden sx={{
          alignItems: 'center'
        }}>
          <Typography
            variant="caption"
            sx={{
              color: 'text.secondary',
              mr: 0.5
            }}>
            Less
          </Typography>
          {[ramp.empty, ...ramp.steps].map((fill) => (
            <Box key={fill} sx={{ width: '0.625rem', height: '0.625rem', borderRadius: '2px', bgcolor: fill }} />
          ))}
          <Typography
            variant="caption"
            sx={{
              color: 'text.secondary',
              ml: 0.5
            }}>
            More
          </Typography>
        </Stack>
      </Stack>

      <Box sx={{ ...visuallyHidden, top: 0, left: 0 }}>
        <table>
          <caption>{label}</caption>
          <thead>
            <tr>
              <th scope="col">Month</th>
              <th scope="col">Changes</th>
              <th scope="col">Comments</th>
              <th scope="col">Active days</th>
            </tr>
          </thead>
          <tbody>
            {months.map((m) => (
              <tr key={m.name}>
                <th scope="row">{m.fullName}</th>
                <td>{m.changes}</td>
                <td>{m.comments}</td>
                <td>{m.days}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </Box>
    </Box>
  );
}
