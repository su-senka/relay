import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { useState } from 'react';
import { ThemeProvider } from '@mui/material';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { buildTheme } from '../theme';
import { NotificationSettingsButton } from './NotificationSettingsButton';
import { SettingsGroup, SwitchRow } from './SettingsGroup';
import { ToastProvider } from './ToastProvider';

const mocks = vi.hoisted(() => ({ get: vi.fn(), upsert: vi.fn() }));
vi.mock('../api/clients/notificationSettings', () => ({
  notificationSettingsApi: { get: mocks.get, upsert: mocks.upsert },
}));

function wrap(node: React.ReactNode, mode: 'light' | 'dark' = 'light') {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: false } } });
  return render(
    <QueryClientProvider client={client}>
      <ThemeProvider theme={buildTheme(mode)}>
        <ToastProvider>{node}</ToastProvider>
      </ThemeProvider>
    </QueryClientProvider>,
  );
}

type Css = Record<string, unknown>;
const px = (v: unknown) => Number.parseFloat(String(v));

describe('switch geometry', () => {
  it.each(['light', 'dark'] as const)('keeps the thumb inset equally on every side in both states (%s)', (mode) => {
    const theme = buildTheme(mode);
    const root = (theme.components!.MuiSwitch!.styleOverrides!.root as (p: { theme: typeof theme }) => Css)({ theme });

    for (const size of [root, root['&.MuiSwitch-sizeSmall'] as Css]) {
      const base = size['& .MuiSwitch-switchBase'] as Css;
      const thumb = size['& .MuiSwitch-thumb'] as Css;
      const inset = px(base.padding);
      const travel = px(/translateX\((\d+)px\)/.exec(String((base['&.Mui-checked'] as Css).transform))![1]);

      // Vertically centred, and the gap to the far edge when on equals the gap when off.
      expect(px(size.height) - px(thumb.height)).toBe(2 * inset);
      expect(px(size.width) - px(thumb.width) - travel).toBe(2 * inset);
    }
  });
});

describe('floating label', () => {
  it.each(['light', 'dark'] as const)('is opaque, so the focus halo cannot run through it (%s)', (mode) => {
    const theme = buildTheme(mode);
    const outlined = (theme.components!.MuiInputLabel!.styleOverrides!.outlined as (p: { theme: typeof theme }) => Css)({ theme });
    const background = String((outlined['&.MuiInputLabel-shrink'] as Css).background);

    expect(background.endsWith(` ${theme.palette.background.paper}`)).toBe(true);
  });
});

describe('SwitchRow', () => {
  function Row({ disabled = false }: { disabled?: boolean }) {
    const [on, setOn] = useState(false);
    return (
      <SettingsGroup>
        <SwitchRow label="Comments" description="When someone adds a comment" checked={on} onChange={setOn} disabled={disabled} />
      </SettingsGroup>
    );
  }

  it('is named by its label, described by its line, and toggles from anywhere on the row', () => {
    wrap(<Row />);

    const toggle = screen.getByRole('switch', { name: 'Comments' });
    expect(toggle).toHaveAccessibleDescription('When someone adds a comment');
    expect(toggle).not.toBeChecked();

    fireEvent.click(screen.getByText('When someone adds a comment'));
    expect(toggle).toBeChecked();
  });

  it('does not toggle while disabled', () => {
    wrap(<Row disabled />);

    fireEvent.click(screen.getByText('Comments'));
    expect(screen.getByRole('switch', { name: 'Comments' })).not.toBeChecked();
  });
});

describe('NotificationsSettingsButton', () => {
  // A server that remembers: the refetch after a save returns what was saved.
  let stored = 7;
  beforeEach(() => {
    stored = 7;
    mocks.get.mockReset().mockImplementation(async () => ({ assignmentId: 5, settings: stored }));
    mocks.upsert.mockReset().mockImplementation(async (_id: number, settings: number) => {
      stored = settings;
      return { assignmentId: 5, settings };
    });
  });

  async function openPopover() {
    wrap(<NotificationSettingsButton assignmentId={5} />);
    await waitFor(() => expect(mocks.get).toHaveBeenCalled());
    fireEvent.click(screen.getByRole('button', { name: /^Task notifications/ }));
    return screen.findByRole('switch', { name: 'Comments' });
  }

  it('applies a switch at once, without a Save button, and leaves flags it does not show alone', async () => {
    const comments = await openPopover();

    expect(screen.queryByRole('button', { name: 'Save' })).not.toBeInTheDocument();
    fireEvent.click(comments);

    // 7 = task changes | attachments | comments; switching comments off keeps the other two.
    await waitFor(() => expect(mocks.upsert).toHaveBeenCalledWith(5, 3));
    expect(comments).not.toBeChecked();
  });

  it('quick taps on every switch save what the switches show, in order', async () => {
    // A slow server: each save and each refetch takes a while, so they overlap the next tap.
    const later = <T,>(value: () => T) => new Promise<T>((resolve) => setTimeout(() => resolve(value()), 30));
    mocks.get.mockImplementation(() => later(() => ({ assignmentId: 5, settings: stored })));
    mocks.upsert.mockImplementation((_id: number, settings: number) =>
      later(() => { stored = settings; return { assignmentId: 5, settings }; }));
    await openPopover();

    for (const label of ['Task changes', 'Comments', 'Attachments'])
      fireEvent.click(screen.getByRole('switch', { name: label }));

    await waitFor(() => expect(mocks.upsert).toHaveBeenCalledTimes(3));
    expect(mocks.upsert.mock.calls.map(([, flags]) => flags)).toEqual([6, 2, 0]);
    await waitFor(() => expect(stored).toBe(0));
    for (const label of ['Task changes', 'Comments', 'Attachments'])
      await waitFor(() => expect(screen.getByRole('switch', { name: label })).not.toBeChecked());
  });

  it('puts the switch back and says so when saving fails', async () => {
    mocks.upsert.mockRejectedValue(new Error('down'));
    const comments = await openPopover();

    fireEvent.click(comments);

    // The open popover is modal, so the toast outside it is aria-hidden until it closes.
    expect(await screen.findByText("Couldn't save the notification settings.")).toBeInTheDocument();
    await waitFor(() => expect(comments).toBeChecked());
  });
});
