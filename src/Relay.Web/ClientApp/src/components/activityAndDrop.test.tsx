import { describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { ThemeProvider } from '@mui/material';
import { buildTheme } from '../theme';
import { activityRamp } from '../theme/tokens';
import { ActivityCalendar } from './ActivityCalendar';
import { FileDropZone } from './FileDropZone';

const wrap = (node: React.ReactNode, mode: 'light' | 'dark' = 'light') =>
  render(<ThemeProvider theme={buildTheme(mode)}>{node}</ThemeProvider>);

const days = [
  { date: '2025-03-03', changes: 4, comments: 0 },
  { date: '2025-03-04', changes: 1, comments: 2 },
  { date: '2025-12-31', changes: 0, comments: 1 },
];

describe('ActivityCalendar', () => {
  it.each(['light', 'dark'] as const)('draws a square for every day of the year in %s mode, darkest for the busiest', (mode) => {
    const { container } = wrap(<ActivityCalendar year={2025} days={days} label="Activity" />, mode);

    const squares = container.querySelectorAll('rect');
    expect(squares).toHaveLength(365);
    const fills = Array.from(squares).map((r) => r.getAttribute('fill'));
    // 3 March has the most (4), so it gets the last step; 1 January, empty, the empty colour.
    expect(fills[61]).toBe(activityRamp[mode].steps[3]);
    expect(fills[0]).toBe(activityRamp[mode].empty);
  });

  it('names the year for a screen reader and lists it by month in a table', () => {
    wrap(<ActivityCalendar year={2025} days={days} label="Activity" />);

    expect(screen.getByRole('img')).toHaveAccessibleName('Activity: 8 entries, 3 active days');
    const march = screen.getByRole('rowheader', { name: 'March' }).closest('tr')!;
    expect(within(march).getAllByRole('cell').map((c) => c.textContent)).toEqual(['5', '2', '2']);
  });

  it('moves through the days with the arrow keys and says what was done', () => {
    vi.useFakeTimers({ toFake: ['Date'], now: new Date(2025, 2, 3, 12) });
    try {
      wrap(<ActivityCalendar year={2025} days={days} label="Activity" />);
      const chart = screen.getByRole('img');

      // The first key lands on today, 3 March; the next goes a day down.
      fireEvent.keyDown(chart, { key: 'ArrowUp' });
      fireEvent.keyDown(chart, { key: 'ArrowDown' });
      expect(screen.getByText('4 changes')).toBeInTheDocument();
      fireEvent.keyDown(chart, { key: 'ArrowDown' });
      expect(screen.getByText('1 change · 2 comments')).toBeInTheDocument();
      fireEvent.keyDown(chart, { key: 'End' });
      expect(screen.getByText('1 comment')).toBeInTheDocument();
    } finally {
      vi.useRealTimers();
    }
  });
});

describe('FileDropZone', () => {
  const dataTransfer = (files: File[] = []) => ({ types: ['Files'], files, dropEffect: 'none' });

  it('shows the zone only while files are dragged and hands over what is dropped', async () => {
    const onFiles = vi.fn();
    wrap(
      <FileDropZone onFiles={onFiles} hint="They upload right away.">
        <div>Attachments</div>
      </FileDropZone>,
    );
    expect(screen.queryByText('Drop files here')).not.toBeInTheDocument();

    fireEvent.dragEnter(window, { dataTransfer: dataTransfer() });
    const zone = await screen.findByText('Drop files here');

    const file = new File(['x'], 'plan.pdf');
    fireEvent.drop(zone.parentElement!, { dataTransfer: dataTransfer([file]) });
    expect(onFiles).toHaveBeenCalledWith([file]);
    await waitFor(() => expect(screen.queryByText('Drop files here')).not.toBeInTheDocument());
  });

  it('ignores a drag of something that is not a file, and stays hidden when disabled', () => {
    const { rerender } = wrap(
      <FileDropZone onFiles={vi.fn()} hint="">
        <div />
      </FileDropZone>,
    );
    fireEvent.dragEnter(window, { dataTransfer: { types: ['text/plain'] } });
    expect(screen.queryByText('Drop files here')).not.toBeInTheDocument();

    rerender(
      <ThemeProvider theme={buildTheme('light')}>
        <FileDropZone onFiles={vi.fn()} hint="" disabled>
          <div />
        </FileDropZone>
      </ThemeProvider>,
    );
    fireEvent.dragEnter(window, { dataTransfer: dataTransfer() });
    expect(screen.queryByText('Drop files here')).not.toBeInTheDocument();
  });
});
