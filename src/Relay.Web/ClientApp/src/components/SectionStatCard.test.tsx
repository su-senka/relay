import { describe, expect, it } from 'vitest';
import { render, screen } from '@testing-library/react';
import { ThemeProvider } from '@mui/material';
import { MemoryRouter } from 'react-router';
import { buildTheme } from '../theme';
import { statuses } from '../lib/format';
import { SectionStatCard } from './SectionStatCard';

const section = { id: 7, name: 'Service Desk', totalAssignments: 47, totalCompletedCount: 13, totalLateCount: 19, totalCanceledCount: 7 };

function renderCard(c = section) {
  return render(
    <ThemeProvider theme={buildTheme('light')}>
      <MemoryRouter>
        <SectionStatCard section={c} />
      </MemoryRouter>
    </ThemeProvider>,
  );
}

describe('SectionStatCard', () => {
  it('links every number to its Tasks segment, filtered to the section, every level; the card itself is Total', () => {
    renderCard();
    const href = (name: string) => screen.getByRole('link', { name }).getAttribute('href');

    // The card counts every level, so Tasks opens with "Flat list" on (sub=1).
    expect(href('Service Desk')).toBe('/assignments?ctr=7&sub=1');
    expect(href('Total: 47 – Service Desk')).toBe('/assignments?ctr=7&sub=1');
    expect(href('Completed: 13 – Service Desk')).toBe(`/assignments?ctr=7&sub=1&s=${statuses.completed.filter}`);
    expect(href('Overdue: 19 – Service Desk')).toBe(`/assignments?ctr=7&sub=1&s=${statuses.overdue.filter}`);
  });

  it('nests no link inside another', () => {
    const { container } = renderCard();
    expect(container.querySelectorAll('a a')).toHaveLength(0);
  });

  it('leaves Canceled out of the rate', () => {
    renderCard();
    // 13 of (47 − 7) = 32.5 → 33 %, not 13 of 47 = 28 %.
    expect(screen.getByText('33 %')).toBeInTheDocument();
  });

  it('shows no rate when every task was cancelled', () => {
    renderCard({ ...section, totalAssignments: 3, totalCompletedCount: 0, totalLateCount: 0, totalCanceledCount: 3 });
    expect(screen.getByText('–')).toBeInTheDocument();
    expect(screen.queryByText(/%/)).not.toBeInTheDocument();
  });
});
