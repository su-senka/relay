import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen } from '@testing-library/react';
import { ThemeProvider } from '@mui/material';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { MemoryRouter, Route, Routes } from 'react-router';
import { AssignmentState, type AssignmentRef } from '../../api/contracts';
import { buildTheme } from '../../theme';
import { RefChip } from './RefChip';
import { RefsContext } from './useRefs';

// a `#` chip drawn from live data.
vi.mock('../../api/clients/refs', () => ({ refsApi: { resolve: vi.fn() } }));
vi.mock('../../auth/useUser', () => ({ useUser: () => ({ data: { id: 'me' } }) }));

const theme = buildTheme('light');

const ongoing: AssignmentRef = {
  id: 5, visible: true, code: '1000 26 001 004', name: 'Zajistit podklady', state: AssignmentState.Ongoing,
  dateOfExpectedCompletion: '2099-12-31T00:00:00Z', canceledByAncestor: false, solvers: ['Sam Carter'],
  parent: { code: '1000 26 001', name: 'Café' },
};

function chip(ref: AssignmentRef | undefined, inEditor = false) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  const refs = ref ? new Map([[5, ref]]) : undefined;
  return render(
    <QueryClientProvider client={client}>
      <ThemeProvider theme={theme}>
        <MemoryRouter initialEntries={['/']}>
          <Routes>
            <Route
              path="/"
              element={
                <RefsContext.Provider value={{ refs }}>
                  <RefChip kind="assignment" id="5" fallback="#1000 26 001 004" inEditor={inEditor} />
                </RefsContext.Provider>
              }
            />
            <Route path="/assignments/5" element={<div>detail 5</div>} />
          </Routes>
        </MemoryRouter>
      </ThemeProvider>
    </QueryClientProvider>,
  );
}

describe('RefChip (assignment)', () => {
  beforeEach(() => vi.useRealTimers());

  it('shows the short code without the department and the title, and links to the task', () => {
    chip(ongoing);

    const link = screen.getByRole('link', { name: /#26 001 004 Zajistit podklady/ });
    expect(link).toHaveAttribute('href', '/assignments/5');
    expect(screen.queryByText(/1000/)).toBeNull();
  });

  it('a click opens the task', () => {
    chip(ongoing);

    fireEvent.click(screen.getByRole('link'));

    expect(screen.getByText('detail 5')).toBeInTheDocument();
  });

  it('hovering shows the preview: whole code, parent, Solver and Open', async () => {
    chip(ongoing);

    fireEvent.mouseOver(screen.getByRole('link'));

    expect(await screen.findByRole('link', { name: 'Open' }, { timeout: 2000 })).toHaveAttribute('href', '/assignments/5');
    expect(screen.getByText('1000 26 001 004')).toBeInTheDocument();
    expect(screen.getByText(/in 1000 26 001 – Café/)).toBeInTheDocument();
    expect(screen.getByText('Solver: Sam Carter')).toBeInTheDocument();
  });

  it('a finished task is drawn muted', () => {
    chip({ ...ongoing, state: AssignmentState.Completed });

    expect(screen.getByRole('link')).toHaveStyle({ color: theme.palette.text.secondary });
  });

  it('a task the reader may not open is a stub: no title, no link, not focusable', () => {
    chip({ id: 5, visible: false });

    expect(screen.getByText('#? · no access')).toBeInTheDocument();
    expect(screen.queryByRole('link')).toBeNull();
    expect(screen.queryByText(/Zajistit/)).toBeNull();
  });

  it('shows the stored text, muted, while it loads', () => {
    chip(undefined);

    expect(screen.getByText('#1000 26 001 004')).toHaveStyle({ color: theme.palette.text.secondary });
  });

  it('in the editor a click selects it and never navigates', () => {
    chip(ongoing, true);

    expect(screen.queryByRole('link')).toBeNull();
    fireEvent.click(screen.getByText('Zajistit podklady'));
    expect(screen.queryByText('detail 5')).toBeNull();
  });
});
