import { useEffect, useState } from 'react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { act, fireEvent, render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router';
import { Button, ThemeProvider } from '@mui/material';
import { buildTheme } from '../theme';
import { motion } from '../theme/tokens';
import { useShake } from '../hooks/useShake';
import { CardStack } from './CardStack';
import { NotificationBadge } from './NotificationBadge';
import { PinToggle } from './PinToggle';
import { QueryStateGate } from './QueryStateGate';
import { ScrollFeed } from './ScrollFeed';
import { SubtleNumber } from './SubtleNumber';
import { useToast } from '../context/toast';
import { ToastProvider } from './ToastProvider';

function wrap(node: React.ReactNode, mode: 'light' | 'dark' = 'light') {
  return render(
    <ThemeProvider theme={buildTheme(mode)}>
      <MemoryRouter>{node}</MemoryRouter>
    </ThemeProvider>,
  );
}

afterEach(() => {
  vi.useRealTimers();
});

describe('motion tokens', () => {
  it('samples the spring into a CSS linear() curve that starts at 0 and ends at 1', () => {
    expect(motion.curve.spring).toMatch(/^linear\(0\.0000, .*, 1\)$/);
  });
});

describe('micro-interactions in both modes', () => {
  it.each(['light', 'dark'] as const)('render in %s mode', (mode) => {
    wrap(
      <>
        <NotificationBadge count={3}>
          <span>zvonek</span>
        </NotificationBadge>
        <PinToggle pinned={false} onToggle={() => {}} />
        <CardStack label="Pinned">
          <a href="/a/1">First</a>
          <a href="/a/2">Second</a>
        </CardStack>
        <SubtleNumber value={12} />
      </>,
      mode,
    );
    expect(screen.getByText('3')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Pin' })).toBeInTheDocument();
    expect(screen.getByRole('list', { name: 'Pinned' })).toBeInTheDocument();
    expect(screen.getByText('12')).toBeInTheDocument();
  });
});

describe('NotificationsBadge', () => {
  it('caps the count, and keeps the last count while it closes', () => {
    const { rerender } = wrap(<NotificationBadge count={120}>x</NotificationBadge>);
    expect(screen.getByText('99+')).toBeInTheDocument();

    rerender(
      <ThemeProvider theme={buildTheme('light')}>
        <MemoryRouter>
          <NotificationBadge count={0}>x</NotificationBadge>
        </MemoryRouter>
      </ThemeProvider>,
    );
    // Still painted (shrinking away), not blanked to 0, and closed.
    expect(screen.getByText('99+').closest('[data-open]')).toHaveAttribute('data-open', 'false');
  });
});

describe('SubtleNumber', () => {
  function Figure({ value }: { value: number | string }) {
    return (
      <ThemeProvider theme={buildTheme('light')}>
        <span data-testid="figure">
          <SubtleNumber value={value} />
        </span>
      </ThemeProvider>
    );
  }

  it('is plain text first, then swaps only the characters that changed', () => {
    const { rerender, container } = render(<Figure value={1284} />);
    expect(screen.getByTestId('figure')).toHaveTextContent(/^1284$/);
    expect(container.querySelector('.relay-figure-new')).toBeNull();

    rerender(<Figure value={1289} />);
    const fresh = [...container.querySelectorAll('.relay-figure-new')].map((n) => n.textContent);
    const old = [...container.querySelectorAll('.relay-figure-old')];
    expect(fresh).toEqual(['9']);
    expect(old.map((n) => n.textContent)).toEqual(['4']);
    // The outgoing digit is hidden from assistive technology: only "1289" is read.
    expect(old[0]).toHaveAttribute('aria-hidden');
  });

  it('fades a figure that changed length in whole, with nothing to cross from', () => {
    const { rerender, container } = render(<Figure value={99} />);
    rerender(<Figure value={100} />);
    expect(container.querySelectorAll('.relay-figure-new')).toHaveLength(3);
    expect(container.querySelector('.relay-figure-old')).toBeNull();
  });
});

describe('PinToggle', () => {
  function Harness() {
    const [pinned, setPinned] = useState(false);
    return <PinToggle pinned={pinned} onToggle={() => setPinned((p) => !p)} />;
  }

  it('is a pressed/unpressed button that sprays only when pinning', () => {
    const { container } = wrap(<Harness />);
    const button = screen.getByRole('button', { name: 'Pin' });
    expect(button).toHaveAttribute('aria-pressed', 'false');
    expect(container.querySelectorAll('i')).toHaveLength(0);

    fireEvent.click(button);
    expect(screen.getByRole('button', { name: 'Unpin' })).toHaveAttribute('aria-pressed', 'true');
    expect(container.querySelectorAll('i')).toHaveLength(8);

    fireEvent.click(screen.getByRole('button', { name: 'Unpin' }));
    expect(screen.getByRole('button', { name: 'Pin' })).toHaveAttribute('aria-pressed', 'false');
    expect(container.querySelectorAll('i')).toHaveLength(0);
  });
});

describe('CardStack', () => {
  it('is a plain list of its cards, with the links inside reachable', () => {
    wrap(
      <CardStack label="Pinned">
        <a href="/a/1">First</a>
        <a href="/a/2">Second</a>
        <a href="/a/3">Third</a>
      </CardStack>,
    );
    const list = screen.getByRole('list', { name: 'Pinned' });
    expect(list.querySelectorAll(':scope > li')).toHaveLength(3);
    expect(screen.getByRole('link', { name: 'Third' })).toHaveAttribute('href', '/a/3');
  });
});

describe('QueryStateGate reveal', () => {
  let mounts = 0;
  function Content() {
    useEffect(() => {
      mounts += 1;
    }, []);
    return <p>Obsah</p>;
  }

  it('cross-fades from the placeholder without remounting the content afterwards', () => {
    vi.useFakeTimers();
    mounts = 0;
    const gate = (isPending: boolean) => (
      <ThemeProvider theme={buildTheme('light')}>
        <QueryStateGate isPending={isPending} error={null} fallback={<p>Deputy</p>}>
          <Content />
        </QueryStateGate>
      </ThemeProvider>
    );
    const { rerender } = render(gate(true));
    expect(screen.getByText('Deputy')).toBeInTheDocument();

    rerender(gate(false));
    // Both for a moment: the placeholder leaving (hidden from assistive technology), the content arriving.
    expect(screen.getByText('Obsah')).toBeInTheDocument();
    expect(screen.getByText('Deputy').closest('[aria-hidden]')).not.toBeNull();

    act(() => vi.advanceTimersByTime(motion.duration.reveal));
    expect(screen.queryByText('Deputy')).not.toBeInTheDocument();
    expect(mounts).toBe(1);
  });

  it('shows cached content at once, with nothing to reveal', () => {
    render(
      <ThemeProvider theme={buildTheme('light')}>
        <QueryStateGate isPending={false} error={null} fallback={<p>Deputy</p>}>
          <p>Obsah</p>
        </QueryStateGate>
      </ThemeProvider>,
    );
    expect(screen.getByText('Obsah')).toBeInTheDocument();
    expect(screen.queryByText('Deputy')).not.toBeInTheDocument();
  });
});

describe('useShake', () => {
  function Save() {
    const shake = useShake<HTMLButtonElement>();
    return (
      <Button ref={shake.ref} onClick={shake.shake} onAnimationEnd={shake.onAnimationEnd} sx={shake.sx}>
        Save
      </Button>
    );
  }

  it('marks the control as shaking and clears it when the shake ends', () => {
    wrap(<Save />);
    const button = screen.getByRole('button', { name: 'Save' });
    fireEvent.click(button);
    expect(button).toHaveClass('relay-shaking');
    fireEvent.animationEnd(button);
    expect(button).not.toHaveClass('relay-shaking');
  });
});

describe('toast transition', () => {
  function Trigger() {
    const toast = useToast();
    return <button onClick={() => toast('Task pinned.')}>Show</button>;
  }

  it('shows the toast, and removes it once its exit has run', () => {
    vi.useFakeTimers();
    wrap(
      <ToastProvider>
        <Trigger />
      </ToastProvider>,
    );
    fireEvent.click(screen.getByRole('button', { name: 'Show' }));
    expect(screen.getByText('Task pinned.')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'Close' }));
    expect(screen.getByText('Task pinned.')).toBeInTheDocument();
    act(() => vi.advanceTimersByTime(motion.duration.toastOut));
    expect(screen.queryByText('Task pinned.')).not.toBeInTheDocument();
  });
});

describe('ScrollFeed', () => {
  it('fades only the edges that have rows beyond them, and follows the scroll', () => {
    wrap(
      <ScrollFeed label="Rows" maxHeight="10rem">
        {[1, 2, 3].map((i) => (
          <li key={i}>{`Row ${i}`}</li>
        ))}
      </ScrollFeed>,
    );
    const feed = screen.getByRole('list', { name: 'Rows' });
    // jsdom lays nothing out: give the box a 100px window onto 300px of rows.
    Object.defineProperty(feed, 'clientHeight', { configurable: true, value: 100 });
    Object.defineProperty(feed, 'scrollHeight', { configurable: true, value: 300 });

    fireEvent.scroll(feed, { target: { scrollTop: 0 } });
    expect(feed).not.toHaveAttribute('data-more-above');
    expect(feed).toHaveAttribute('data-more-below');

    fireEvent.scroll(feed, { target: { scrollTop: 100 } });
    expect(feed).toHaveAttribute('data-more-above');
    expect(feed).toHaveAttribute('data-more-below');

    fireEvent.scroll(feed, { target: { scrollTop: 200 } });
    expect(feed).toHaveAttribute('data-more-above');
    expect(feed).not.toHaveAttribute('data-more-below');
  });
});
