import { fireEvent, render, screen } from '@testing-library/react';
import { YearProvider } from './YearProvider';
import { useSelectedYear, yearOptions } from './year';
import { currentYear } from '../lib/format';

function Probe() {
  const { year, setYear } = useSelectedYear();
  return (
    <>
      <span data-testid="year">{year}</span>
      <button onClick={() => setYear(currentYear - 2)}>change</button>
    </>
  );
}

describe('YearProvider', () => {
  beforeEach(() => window.localStorage.clear());

  it('offers next year down to five years back', () => {
    expect(yearOptions).toEqual(Array.from({ length: 7 }, (_, i) => currentYear + 1 - i));
  });

  it('defaults to the current year', () => {
    render(
      <YearProvider>
        <Probe />
      </YearProvider>,
    );

    expect(screen.getByTestId('year')).toHaveTextContent(String(currentYear));
  });

  it('persists the selection and restores it on next mount', () => {
    const { unmount } = render(
      <YearProvider>
        <Probe />
      </YearProvider>,
    );

    fireEvent.click(screen.getByRole('button', { name: 'change' }));
    expect(screen.getByTestId('year')).toHaveTextContent(String(currentYear - 2));

    unmount();
    render(
      <YearProvider>
        <Probe />
      </YearProvider>,
    );
    expect(screen.getByTestId('year')).toHaveTextContent(String(currentYear - 2));
  });

  it('ignores a stored year outside the selectable range', () => {
    window.localStorage.setItem('relay.selectedYear', '1999');
    render(
      <YearProvider>
        <Probe />
      </YearProvider>,
    );

    expect(screen.getByTestId('year')).toHaveTextContent(String(currentYear));
  });
});
