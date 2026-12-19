import { describe, expect, it } from 'vitest';
import { fireEvent, render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router';
import { ThemeProvider } from '@mui/material';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { buildTheme } from '../theme';
import { dataPalette, neutral } from '../theme/tokens';
import { SectionStatCard } from './SectionStatCard';
import { HBar } from './HBar';
import { LockDialog } from './LockDialog';
import { PageHeader } from './PageHeader';
import { SectionHeader } from './SectionHeader';
import { StatTile } from './StatTile';
import { Surface } from './Surface';
import { TrendChart } from './TrendChart';
import { RichHtml } from './RichHtml';

const months = Array.from({ length: 12 }, (_, i) => ({ month: i + 1, completed: i * 2 }));

function wrap(node: React.ReactNode, mode: 'light' | 'dark' = 'light') {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={client}>
      <ThemeProvider theme={buildTheme(mode)}>
        <MemoryRouter>{node}</MemoryRouter>
      </ThemeProvider>
    </QueryClientProvider>,
  );
}

describe('breakpoints', () => {
  it('are in em, so a larger browser text size gets the narrower layout', () => {
    // px breakpoints ignore the text size: at 200% a 1440px window kept the desktop table and
    // inspector around text twice the size and scrolled sideways (browser pass B3/B4).
    const theme = buildTheme('light');
    expect(theme.breakpoints.up('md')).toBe('@media (min-width:56.25em)');
    expect(theme.breakpoints.down('sm')).toMatch(/em\)$/);
  });
});

describe('design system smoke', () => {
  it.each(['light', 'dark'] as const)('renders the dashboard pieces in %s mode', (mode) => {
    wrap(
      <>
        <PageHeader title="Dashboard" subtitle="ABC · rok 2026" />
        <SectionHeader title="Sections" meta="4 sections" />
        <Surface title="My tasks" subtitle="Across all roles">
          <StatTile label="Ongoing" value={12} tone="info" onClick={() => {}} />
          <HBar label="Ongoing" value={8} max={20} color={buildTheme(mode).app.data.info} trailing={8} onClick={() => {}} />
          <TrendChart data={months} />
        </Surface>
        <SectionStatCard
          section={{ id: 1, name: 'Department', totalAssignments: 10, totalCompletedCount: 8, totalLateCount: 1, totalCanceledCount: 0 }}
        />
      </>,
      mode,
    );

    expect(screen.getByText('Dashboard')).toBeInTheDocument();
    expect(screen.getByRole('img', { name: /Completed tasks by month/ })).toBeInTheDocument();
    expect(screen.getByText('80 %')).toBeInTheDocument();
  });

  it('lets the keyboard read the chart: arrows move through the months and show the tooltip', () => {
    wrap(<TrendChart data={months} />);

    const plot = screen.getByRole('img', { name: /Completed tasks by month/ });
    expect(plot).toHaveAttribute('tabindex', '0');

    fireEvent.keyDown(plot, { key: 'Home' });
    expect(screen.getByText('0 completed')).toBeInTheDocument();

    fireEvent.keyDown(plot, { key: 'ArrowRight' });
    expect(screen.getByText('2 completed')).toBeInTheDocument();

    fireEvent.blur(plot);
    expect(screen.queryByText('2 completed')).not.toBeInTheDocument();
  });

  // The dashboard adds "Created"; one series stays legend-free (the person page).
  it('draws a second, Created line with a legend, both values in the tooltip and the table', () => {
    const both = months.map((m) => ({ ...m, created: m.month + 10 }));
    wrap(<TrendChart data={both} />);

    const plot = screen.getByRole('img', { name: 'Completed and created tasks by month, 132 completed, 198 created' });
    // The legend (a caption span); the table repeats the names as column headers.
    expect(screen.getByText('Completed', { selector: 'li span' })).toBeInTheDocument();
    expect(screen.getByText('Created', { selector: 'li span' })).toBeInTheDocument();

    fireEvent.keyDown(plot, { key: 'Home' });
    expect(screen.getByText('0 completed')).toBeInTheDocument();
    expect(screen.getByText('11 vzniklo')).toBeInTheDocument();
    expect(screen.getByRole('columnheader', { name: 'Created' })).toBeInTheDocument();
  });

  it('has no legend and no second line for one series', () => {
    wrap(<TrendChart data={months} />);
    expect(screen.queryByText('Created')).not.toBeInTheDocument();
    expect(screen.queryByRole('columnheader')).not.toBeInTheDocument();
  });

  it('colours an alerting stat value with its status hue and leaves others in ink', () => {
    wrap(
      <>
        <StatTile label="Overdue" value={3} tone="danger" alert />
        <StatTile label="Total" value={9} />
      </>,
    );

    const hue = buildTheme('light').app.data.danger;
    expect(getComputedStyle(screen.getByText('3')).color).toBe(
      `rgb(${parseInt(hue.slice(1, 3), 16)}, ${parseInt(hue.slice(3, 5), 16)}, ${parseInt(hue.slice(5, 7), 16)})`,
    );
    expect(getComputedStyle(screen.getByText('9')).color).not.toBe(getComputedStyle(screen.getByText('3')).color);
  });

  // A figure that is not a state (department) draws no dot, so it can't read as Canceled grey.
  it('draws a stat dot for a status tone and none without a tone', () => {
    wrap(
      <>
        <StatTile label="Ongoing" value={4} tone="info" />
        <StatTile label="Total" value={9} />
      </>,
    );
    const dots = (label: string) => screen.getByText(label).parentElement!.querySelectorAll('[aria-hidden="true"]').length;
    expect(dots('Ongoing')).toBe(1);
    expect(dots('Total')).toBe(0);
  });

  it('renders the lock disclosure dialog', async () => {
    wrap(
      <LockDialog
        assignmentId={1}
        isLocked={false}
        open
        pending={false}
        onConfirm={() => {}}
        onClose={() => {}}
      />,
    );
    expect(await screen.findByText('Lock task')).toBeInTheDocument();
  });
});

// The status hues, recomputed rather than trusted.
function luminance(hex: string) {
  const [r, g, b] = [1, 3, 5].map((i) => {
    const c = parseInt(hex.slice(i, i + 2), 16) / 255;
    return c <= 0.04045 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4;
  });
  return 0.2126 * r + 0.7152 * g + 0.0722 * b;
}
function contrast(a: string, b: string) {
  const [hi, lo] = [luminance(a), luminance(b)].sort((x, y) => y - x);
  return (hi + 0.05) / (lo + 0.05);
}

// Item 8b: a named text colour takes each mode's shade; a link is ink with an underline.
describe('rich text', () => {
  const rgb = (hex: string) => `rgb(${parseInt(hex.slice(1, 3), 16)}, ${parseInt(hex.slice(3, 5), 16)}, ${parseInt(hex.slice(5, 7), 16)})`;

  it.each(['light', 'dark'] as const)('%s: a coloured word wears that mode\'s shade, a link stays ink', (mode) => {
    wrap(<RichHtml html={'<p><span data-color="red">pozor</span> <a href="https://x.cz">odkaz</a></p>'} />, mode);
    const theme = buildTheme(mode);

    expect(getComputedStyle(screen.getByText('pozor')).color).toBe(rgb(theme.app.data.danger));
    const link = screen.getByRole('link', { name: 'odkaz' });
    expect(getComputedStyle(link).color).toBe(rgb(theme.palette.text.primary));
    expect(getComputedStyle(link).textDecoration).toContain('underline');
  });
});

describe('status palette', () => {
  const surfaces = { light: [neutral[0], neutral[100]], dark: [neutral[900], neutral[950]] } as const;
  const text = ['info', 'review', 'approaching', 'danger', 'done'] as const;

  it.each(['light', 'dark'] as const)('%s: every status hue reads as text (4.5:1) on card and canvas', (mode) => {
    for (const key of text)
      for (const bg of surfaces[mode]) expect(contrast(dataPalette[mode][key], bg), `${key} on ${bg}`).toBeGreaterThanOrEqual(4.5);
  });

  it.each(['light', 'dark'] as const)('%s: marks (the focus ring, the canceled bar, the Created line) clear 3:1', (mode) => {
    for (const key of ['focus', 'mutedMark', 'created'] as const)
      for (const bg of surfaces[mode]) expect(contrast(dataPalette[mode][key], bg), `${key} on ${bg}`).toBeGreaterThanOrEqual(3);
  });

  it.each(['light', 'dark'] as const)('%s: one hue per state, and the accent is ink, not a hue', (mode) => {
    const hues = text.map((k) => dataPalette[mode][k]);
    expect(new Set(hues).size).toBe(hues.length);
    expect(dataPalette[mode].focus).not.toBe(dataPalette[mode].info);
    const primary = buildTheme(mode).palette.primary;
    expect(contrast(primary.main, primary.contrastText)).toBeGreaterThanOrEqual(7);
    // Ink belongs to the accent and to the Created line (not a state), nothing else.
    const ink = Object.entries(dataPalette[mode]).filter(([, v]) => v === primary.main).map(([k]) => k);
    expect(ink.sort()).toEqual(['accent', 'created']);
  });
});
