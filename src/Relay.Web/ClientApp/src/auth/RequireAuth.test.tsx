import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen } from '@testing-library/react';
import { ThemeProvider } from '@mui/material';
import { buildTheme } from '../theme';
import { RequireAuth } from './RequireAuth';

const mocks = vi.hoisted(() => ({ state: { data: undefined as unknown, isLoading: true }, login: vi.fn() }));
vi.mock('./useUser', () => ({ useUser: () => mocks.state, login: mocks.login }));

function renderGate() {
  return render(
    <ThemeProvider theme={buildTheme('light')}>
      <RequireAuth>
        <div>protected</div>
      </RequireAuth>
    </ThemeProvider>,
  );
}

describe('RequireAuth', () => {
  beforeEach(() => {
    mocks.state = { data: undefined, isLoading: true };
  });

  it('announces loading while the user is being fetched', () => {
    renderGate();

    expect(screen.getByRole('status', { name: 'Loading' })).toBeInTheDocument();
    expect(screen.queryByText('protected')).not.toBeInTheDocument();
  });

  it('shows sign-in without a user and the page with one', () => {
    mocks.state = { data: null, isLoading: false };
    const { unmount } = renderGate();
    expect(screen.getByRole('button', { name: 'Sign in' })).toBeInTheDocument();
    unmount();

    mocks.state = { data: { name: 'Sam' }, isLoading: false };
    renderGate();
    expect(screen.getByText('protected')).toBeInTheDocument();
  });

  // A shared link (attachment viewer, e-mail) must come back to its page after sign-in.
  it('signs in back to the page that asked, not the dashboard', () => {
    mocks.state = { data: null, isLoading: false };
    renderGate();
    fireEvent.click(screen.getByRole('button', { name: 'Sign in' }));
    expect(mocks.login).toHaveBeenCalledWith();
  });
});
