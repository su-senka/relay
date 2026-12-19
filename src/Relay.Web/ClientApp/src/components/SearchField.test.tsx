import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { act, fireEvent, render, screen } from '@testing-library/react';
import { useState } from 'react';
import { SearchField } from './SearchField';

/** Like a list page: the query lives above, and onChange is a new function on every render. */
function Page({ commits }: { commits: string[] }) {
  const [q, setQ] = useState('');
  return (
    <SearchField
      value={q}
      onChange={(next) => {
        commits.push(next);
        setQ(next);
      }}
      label="Search tasks"
      placeholder="Search"
    />
  );
}

describe('SearchField', () => {
  beforeEach(() => vi.useFakeTimers());
  afterEach(() => vi.useRealTimers());

  it('commits typed text after the pause', () => {
    const commits: string[] = [];
    render(<Page commits={commits} />);

    fireEvent.change(screen.getByLabelText('Search tasks'), { target: { value: 'audit' } });
    expect(commits).toEqual([]);
    act(() => vi.advanceTimersByTime(300));

    expect(commits).toEqual(['audit']);
  });

  // Regression: X used to bring the old text back, because the commit re-ran with the stale
  // debounced value when the page's onChange changed identity.
  it('X clears for good and commits nothing else', () => {
    const commits: string[] = [];
    render(<Page commits={commits} />);
    const input = screen.getByLabelText('Search tasks');

    fireEvent.change(input, { target: { value: 'audit' } });
    act(() => vi.advanceTimersByTime(300));
    fireEvent.click(screen.getByRole('button', { name: 'Clear search' }));
    act(() => vi.advanceTimersByTime(1000));

    expect(input).toHaveValue('');
    expect(commits).toEqual(['audit', '']);
  });
});
