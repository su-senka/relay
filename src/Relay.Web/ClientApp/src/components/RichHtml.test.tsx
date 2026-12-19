import { beforeEach, describe, expect, it, vi } from 'vitest';
import { render, screen, waitFor } from '@testing-library/react';
import { ThemeProvider } from '@mui/material';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { MemoryRouter } from 'react-router';
import { AssignmentState } from '../api/contracts';
import { buildTheme } from '../theme';
import { RichHtml } from './RichHtml';

// references in stored rich text become chips.
const mocks = vi.hoisted(() => ({ resolve: vi.fn() }));
vi.mock('../api/clients/refs', () => ({ refsApi: { resolve: mocks.resolve } }));
vi.mock('../auth/useUser', () => ({ useUser: () => ({ data: { id: '7c9e6679-7425-40de-944b-e07fc1f90ae7' } }) }));

function show(html: string) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={client}>
      <ThemeProvider theme={buildTheme('light')}>
        <MemoryRouter>
          <RichHtml html={html} />
        </MemoryRouter>
      </ThemeProvider>
    </QueryClientProvider>,
  );
}

const visible = {
  id: 5, visible: true, code: '26001004', name: 'Zajistit podklady', state: AssignmentState.Ongoing,
  dateOfExpectedCompletion: '2099-12-31T00:00:00Z', solvers: ['Sam Carter'], parent: null,
};

describe('RichHtml references', () => {
  beforeEach(() => {
    mocks.resolve.mockReset().mockResolvedValue({ assignments: [visible, { id: 6, visible: false }] });
  });

  it('resolves all of one text’s # chips in one request and draws them from live data', async () => {
    show(
      '<p>viz <span data-ref="assignment" data-id="5">#26 001 004</span>, ' +
        '<span data-ref="assignment" data-id="6">#26 666</span> a znovu <span data-ref="assignment" data-id="5">#26 001 004</span></p>',
    );

    expect(await screen.findAllByRole('link', { name: /#26 001 004 Zajistit podklady/ })).toHaveLength(2);
    expect(screen.getByText('#? · no access')).toBeInTheDocument();
    expect(mocks.resolve).toHaveBeenCalledTimes(1);
    expect(mocks.resolve).toHaveBeenCalledWith({ assignmentIds: [5, 6] });
    expect(screen.getAllByRole('link')[0]).toHaveAttribute('href', '/assignments/5');
  });

  it('a chip the reader may not open names nothing and links nowhere', async () => {
    show('<p><span data-ref="assignment" data-id="6">#26 666 · Secret task</span></p>');

    expect(await screen.findByText('#? · no access')).toBeInTheDocument();
    expect(screen.queryByText(/Secret/)).toBeNull();
    expect(screen.queryByRole('link')).toBeNull();
  });

  it('shows the fallback text, muted, while it loads', () => {
    mocks.resolve.mockReturnValue(new Promise(() => {}));
    show('<p><span data-ref="assignment" data-id="5">#26 001 004</span></p>');

    expect(screen.getByText('#26 001 004')).toBeInTheDocument();
  });

  it('draws a person as their chip, with no request', async () => {
    show('<p>for <span data-ref="person" data-id="7c9e6679-7425-40de-944b-e07fc1f90ae7">@Sam Carter</span></p>');

    expect(screen.getByText('@Sam Carter')).toBeInTheDocument();
    await waitFor(() => expect(mocks.resolve).not.toHaveBeenCalled());
  });

  it('leaves text without references as it was, colours and links included', () => {
    const { container } = show('<p>a <span data-color="red">b</span> <a href="https://x.cz">c</a></p>');

    expect(container.querySelector('[data-color="red"]')).toHaveTextContent('b');
    expect(container.querySelector('a')).toHaveAttribute('href', 'https://x.cz');
    expect(container.querySelector('a')).toHaveAttribute('target', '_blank');
    expect(mocks.resolve).not.toHaveBeenCalled();
  });
});
