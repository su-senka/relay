import { describe, expect, it, vi } from 'vitest';
import { render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router';
import { ThemeProvider } from '@mui/material';
import { ErrorBoundary } from '../components/ErrorBoundary';
import { buildTheme } from '../theme';
import { AccessDeniedPage } from './AccessDeniedPage';
import { NotFoundPage } from './NotFoundPage';

function renderIn(node: React.ReactNode) {
  return render(
    <ThemeProvider theme={buildTheme('light')}>
      <MemoryRouter>{node}</MemoryRouter>
    </ThemeProvider>,
  );
}

function Crash(): never {
  throw new Error('Cannot read properties of undefined');
}

describe('unavailable pages', () => {
  it('not found: a heading that says so, and one way on', () => {
    renderIn(<NotFoundPage />);
    expect(screen.getByRole('heading', { level: 1, name: 'Page not found' })).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Go to the home page' })).toHaveAttribute('href', '/');
    expect(document.title).toBe('Page not found – Relay');
  });

  it('access denied: says who to ask', () => {
    renderIn(<AccessDeniedPage />);
    expect(screen.getByRole('heading', { level: 1, name: "You don't have access here" })).toBeInTheDocument();
    expect(screen.getByText(/ask your department admin/)).toBeInTheDocument();
  });

  it('a crash keeps the error text for support and reloads the page it happened on', () => {
    vi.spyOn(console, 'error').mockImplementation(() => {});
    const reload = vi.fn();
    vi.stubGlobal('location', { ...window.location, reload });

    renderIn(
      <ErrorBoundary>
        <Crash />
      </ErrorBoundary>,
    );
    expect(screen.getByRole('heading', { level: 1, name: "Couldn't show this page" })).toBeInTheDocument();
    expect(screen.getByText('Cannot read properties of undefined')).toBeInTheDocument();
    screen.getByRole('button', { name: 'Reload' }).click();
    expect(reload).toHaveBeenCalled();

    vi.unstubAllGlobals();
    vi.restoreAllMocks();
  });
});
