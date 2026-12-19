import { describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen } from '@testing-library/react';
import { ThemeProvider } from '@mui/material';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { buildTheme } from '../../theme';
import { FiltersButton, FilterTokens } from './AssignmentFilters';
import { activeFilterCount, emptyView, type ListView } from './listView';

const lookups = { categories: [], sections: [], tags: [], teams: [] };

function renderTokens(patch: Partial<ListView>) {
  render(
    <ThemeProvider theme={buildTheme('light')}>
      <FilterTokens view={{ ...emptyView, ...patch }} lookups={lookups} onChange={vi.fn()} />
    </ThemeProvider>,
  );
}

describe('FilterTokens', () => {
  it('names a closed date range by both ends', () => {
    renderTokens({ from: '2026-01-01', to: '2026-12-31' });
    expect(screen.getByText('Deadline: 1 Jan 2026 – 31 Dec 2026')).toBeInTheDocument();
  });

  it('says an open end in words, not with a trailing "…"', () => {
    renderTokens({ from: '2026-01-01' });
    expect(screen.getByText('Deadline: from 1 Jan 2026')).toBeInTheDocument();
  });

  it('says a range with only its end as "until"', () => {
    renderTokens({ to: '2026-12-31' });
    expect(screen.getByText('Deadline: until 31 Dec 2026')).toBeInTheDocument();
  });
});

describe('FiltersButton', () => {
  const lookupsWithTags = { categories: [], sections: [], tags: [{ id: 4, name: 'Audit' }], teams: [] };

  function renderPanel(patch: Partial<ListView> = {}) {
    const onChange = vi.fn();
    render(
      <QueryClientProvider client={new QueryClient()}>
        <ThemeProvider theme={buildTheme('light')}>
          <FiltersButton view={{ ...emptyView, ...patch }} lookups={lookupsWithTags} onChange={onChange} />
        </ThemeProvider>
      </QueryClientProvider>,
    );
    fireEvent.click(screen.getByRole('button', { name: /^Filters/ }));
    return onChange;
  }

  it('changes nothing while the panel is open, then applies once on "Done"', () => {
    const onChange = renderPanel();

    fireEvent.change(screen.getByLabelText('Due from'), { target: { value: '2026-01-01' } });
    fireEvent.change(screen.getByRole('textbox', { name: 'Task number' }), { target: { value: ' 26 111 ' } });
    expect(onChange).not.toHaveBeenCalled();

    fireEvent.click(screen.getByRole('button', { name: 'Done' }));
    expect(onChange).toHaveBeenCalledTimes(1);
    expect(onChange).toHaveBeenCalledWith({ from: '2026-01-01', codePrefix: '26 111' });
  });

  it('applies on Esc too', () => {
    const onChange = renderPanel();

    fireEvent.change(screen.getByLabelText('Due to'), { target: { value: '2026-12-31' } });
    fireEvent.keyDown(screen.getByRole('dialog', { name: 'Filters' }), { key: 'Escape' });

    expect(onChange).toHaveBeenCalledWith({ to: '2026-12-31' });
  });

  it('applies on a click outside the panel too', () => {
    const onChange = renderPanel();

    fireEvent.change(screen.getByLabelText('Due to'), { target: { value: '2026-12-31' } });
    fireEvent.click(document.querySelector('.MuiBackdrop-root')!);

    expect(onChange).toHaveBeenCalledWith({ to: '2026-12-31' });
  });

  it('reloads nothing when a change is undone before closing', () => {
    const onChange = renderPanel({ from: '2026-01-01' });

    const from = screen.getByLabelText('Due from');
    fireEvent.change(from, { target: { value: '' } });
    fireEvent.change(from, { target: { value: '2026-01-01' } });
    fireEvent.click(screen.getByRole('button', { name: 'Done' }));

    expect(onChange).not.toHaveBeenCalled();
  });

  it('"Clear filters" clears the draft; the list follows when the panel closes', () => {
    const onChange = renderPanel({ from: '2026-01-01', tags: [4] });

    fireEvent.click(screen.getByRole('button', { name: 'Clear filters' }));
    expect(onChange).not.toHaveBeenCalled();
    expect(screen.getByRole('button', { name: 'Clear filters' })).toBeDisabled();

    fireEvent.click(screen.getByRole('button', { name: 'Done' }));
    expect(onChange).toHaveBeenCalledWith({ tags: [], from: null });
  });

  it('opens with what is in force, not with an earlier abandoned draft', () => {
    const onChange = renderPanel();
    fireEvent.change(screen.getByLabelText('Due from'), { target: { value: '2026-01-01' } });
    fireEvent.click(screen.getByRole('button', { name: 'Done' }));
    expect(onChange).toHaveBeenCalledTimes(1);

    // The parent did not take the change (onChange is a mock), so the next panel starts empty.
    fireEvent.click(screen.getByRole('button', { name: /^Filters/ }));
    expect(screen.getByLabelText('Due from')).toHaveValue('');
  });
});

describe('Team', () => {
  const withTeams = { categories: [], sections: [], tags: [], teams: [{ id: 7, name: 'Facilities' }, { id: 8, name: 'Support desk' }] };

  function renderPanel(lookupsUsed: typeof withTeams | typeof lookups, patch: Partial<ListView> = {}) {
    const onChange = vi.fn();
    render(
      <QueryClientProvider client={new QueryClient()}>
        <ThemeProvider theme={buildTheme('light')}>
          <FiltersButton view={{ ...emptyView, ...patch }} lookups={lookupsUsed} onChange={onChange} />
          <FilterTokens view={{ ...emptyView, ...patch }} lookups={lookupsUsed} onChange={onChange} />
        </ThemeProvider>
      </QueryClientProvider>,
    );
    fireEvent.click(screen.getByRole('button', { name: /^Filters/ }));
    return onChange;
  }

  it('picks one of the Department’s teams and names it in a token', () => {
    const onChange = renderPanel(withTeams);
    fireEvent.mouseDown(screen.getByRole('combobox', { name: 'Team' }));
    fireEvent.click(screen.getByRole('option', { name: 'Facilities' }));
    fireEvent.click(screen.getByRole('button', { name: 'Done' }));
    expect(onChange).toHaveBeenCalledWith({ team: 7 });
  });

  it('shows the chosen team as a token and in the panel', () => {
    renderPanel(withTeams, { team: 8 });
    expect(screen.getByText('Team: Support desk')).toBeInTheDocument();
    expect(screen.getByRole('combobox', { name: 'Team' })).toHaveValue('Support desk');
    expect(activeFilterCount({ ...emptyView, team: 8 })).toBe(1);
  });

  it('is not offered while the Department has no team', () => {
    renderPanel(lookups);
    expect(screen.queryByRole('combobox', { name: 'Team' })).not.toBeInTheDocument();
  });
});
