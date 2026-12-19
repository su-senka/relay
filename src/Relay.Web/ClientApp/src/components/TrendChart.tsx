import { useId, useState } from 'react';
import { Box, Typography, useTheme } from '@mui/material';

const MONTH_LABELS = ['Led', 'Úno', 'Bře', 'Dub', 'Kvě', 'Čvn', 'Čvc', 'Srp', 'Zář', 'Říj', 'Lis', 'Pro'];


export function TrendChart({ data }: { data: { month: number; completed: number }[] }) {
  const theme = useTheme();
  const gradientId = useId();
  const [hover, setHover] = useState<number | null>(null);

  
  const W = 640;
  const H = 200;
  const pad = { top: 16, right: 16, bottom: 24, left: 28 };
  const plotW = W - pad.left - pad.right;
  const plotH = H - pad.top - pad.bottom;

  const values = data.map((d) => d.completed);
  const rawMax = Math.max(1, ...values);
  
  const step = Math.max(1, Math.ceil(rawMax / 4));
  const yMax = step * 4;

  const n = data.length;
  const x = (i: number) => pad.left + (n <= 1 ? plotW / 2 : (i / (n - 1)) * plotW);
  const y = (v: number) => pad.top + plotH - (v / yMax) * plotH;
  const baseline = pad.top + plotH;

  const linePath = data.map((d, i) => `${i === 0 ? 'M' : 'L'} ${x(i)} ${y(d.completed)}`).join(' ');
  const areaPath = `${linePath} L ${x(n - 1)} ${baseline} L ${x(0)} ${baseline} Z`;

  const accent = theme.palette.primary.main;
  const grid = theme.palette.divider;
  const axisInk = theme.palette.text.secondary;
  const total = values.reduce((a, b) => a + b, 0);

  const gridLines = [0, 1, 2, 3, 4].map((i) => (yMax / 4) * i);

  return (
    <Box sx={{ position: 'relative', width: '100%' }}>
      <svg
        viewBox={`0 0 ${W} ${H}`}
        preserveAspectRatio="none"
        width="100%"
        role="img"
        aria-label={`Splněné úkoly po měsících, celkem ${total}`}
        style={{ display: 'block', height: 'auto', overflow: 'visible' }}
        onMouseLeave={() => setHover(null)}
      >
        <defs>
          <linearGradient id={gradientId} x1="0" y1="0" x2="0" y2="1">
            <stop offset="0%" stopColor={accent} stopOpacity={0.28} />
            <stop offset="100%" stopColor={accent} stopOpacity={0.02} />
          </linearGradient>
        </defs>

        {}
        {gridLines.map((v) => (
          <g key={v}>
            <line x1={pad.left} y1={y(v)} x2={W - pad.right} y2={y(v)} stroke={grid} strokeWidth={1} />
            <text x={pad.left - 6} y={y(v) + 3} textAnchor="end" fontSize={10} fill={axisInk}>
              {v}
            </text>
          </g>
        ))}

        {}
        {data.map((d, i) => (
          <text key={d.month} x={x(i)} y={H - 6} textAnchor="middle" fontSize={10} fill={axisInk}>
            {MONTH_LABELS[d.month - 1]}
          </text>
        ))}

        <path d={areaPath} fill={`url(#${gradientId})`} />
        <path d={linePath} fill="none" stroke={accent} strokeWidth={2} strokeLinejoin="round" strokeLinecap="round" />

        {}
        {n > 0 && (
          <circle
            cx={x(n - 1)}
            cy={y(data[n - 1].completed)}
            r={4}
            fill={accent}
            stroke={theme.palette.background.paper}
            strokeWidth={2}
          />
        )}

        {}
        {hover !== null && (
          <g>
            <line x1={x(hover)} y1={pad.top} x2={x(hover)} y2={baseline} stroke={accent} strokeWidth={1} strokeDasharray="3 3" />
            <circle
              cx={x(hover)}
              cy={y(data[hover].completed)}
              r={5}
              fill={accent}
              stroke={theme.palette.background.paper}
              strokeWidth={2}
            />
          </g>
        )}

        {}
        {data.map((d, i) => (
          <rect
            key={d.month}
            x={x(i) - (n <= 1 ? plotW / 2 : plotW / (n - 1) / 2)}
            y={pad.top}
            width={n <= 1 ? plotW : plotW / (n - 1)}
            height={plotH + pad.bottom}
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
            left: `${(x(hover) / W) * 100}%`,
            transform: 'translate(-50%, -100%)',
            px: 1,
            py: 0.5,
            bgcolor: 'background.paper',
            border: 1,
            borderColor: 'divider',
            borderRadius: 1,
            boxShadow: 2,
            pointerEvents: 'none',
            whiteSpace: 'nowrap',
          }}
        >
          <Typography variant="caption" color="text.secondary">
            {MONTH_LABELS[data[hover].month - 1]}
          </Typography>
          <Typography variant="body2" sx={{ fontWeight: 600 }}>
            {data[hover].completed} splněno
          </Typography>
        </Box>
      )}
    </Box>
  );
}
