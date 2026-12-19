import { act, render, screen } from '@testing-library/react';
import { ThemeProvider } from '@mui/material';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { useContext } from 'react';
import { ToastContext, type ToastApi } from '../context/toast';
import { buildTheme } from '../theme';
import { ToastProvider } from './ToastProvider';

let api: ToastApi;
function Grab() {
  api = useContext(ToastContext);
  return null;
}

function renderToasts() {
  render(
    <ThemeProvider theme={buildTheme('light')}>
      <ToastProvider>
        <Grab />
      </ToastProvider>
    </ThemeProvider>,
  );
}

describe('ToastProvider', () => {
  beforeEach(() => vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout', 'requestAnimationFrame', 'cancelAnimationFrame', 'Date'] }));
  afterEach(() => vi.useRealTimers());

  it('shows a toast', () => {
    renderToasts();
    act(() => api('Section added.'));
    expect(screen.getByText('Section added.')).toBeInTheDocument();
  });

  // E2E admin.ui "sections" on GitHub: the delete toast came while the add toast was fading out,
  // and the fade's end cleared the new one.
  it('keeps a toast raised while the previous one fades out', () => {
    renderToasts();
    act(() => api('Section added.'));
    act(() => vi.advanceTimersByTime(4000)); // auto-hide: the fade-out starts
    act(() => vi.advanceTimersByTime(100)); // part-way through the 250 ms fade
    act(() => api('Section deleted.'));
    act(() => vi.advanceTimersByTime(1000));
    expect(screen.getByText('Section deleted.')).toBeInTheDocument();
  });

  // The same E2E failure, as it happened: on a slow machine the previous toast's auto-hide fired
  // after the new toast was raised but before it rendered, and closed the new one.
  it('keeps a toast raised just before the previous one hides itself', () => {
    renderToasts();
    act(() => api('Section added.'));
    act(() => vi.advanceTimersByTime(3990));
    act(() => {
      api('Section deleted.');
      vi.advanceTimersByTime(20); // the add toast's auto-hide, before the delete toast renders
    });
    act(() => vi.advanceTimersByTime(1000));
    expect(screen.getByText('Section deleted.')).toBeInTheDocument();
    expect(screen.queryByText('Section added.')).not.toBeInTheDocument();
  });

  it('the close button closes the toast', () => {
    renderToasts();
    act(() => api('Section added.'));
    act(() => screen.getByRole('button', { name: 'Close' }).click());
    act(() => vi.advanceTimersByTime(1000));
    expect(screen.queryByText('Section added.')).not.toBeInTheDocument();
  });
});
