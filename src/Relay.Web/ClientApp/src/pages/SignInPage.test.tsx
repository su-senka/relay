import { describe, expect, it } from 'vitest';
import { render, screen } from '@testing-library/react';
import { ThemeProvider } from '@mui/material';
import { buildTheme } from '../theme';
import { SignInPage } from './SignInPage';

describe('SignInPage', () => {
  it('has one heading, a main landmark and one clear action', () => {
    render(
      <ThemeProvider theme={buildTheme('light')}>
        <SignInPage />
      </ThemeProvider>,
    );

    expect(screen.getByRole('main')).toBeInTheDocument();
    expect(screen.getByRole('heading', { level: 1, name: 'Relay' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Sign in' })).toBeInTheDocument();
    expect(document.title).toBe('Sign in – Relay');
  });
});
