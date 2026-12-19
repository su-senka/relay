import { render, screen } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { PAGE_CONTENT_ATTR, useViewportFill } from './useViewportFill';

/** Shows the measured room, so a test reads it from the page. */
function Box({ enabled = true, toScreenBottom = false }: { enabled?: boolean; toScreenBottom?: boolean }) {
  const fill = useViewportFill<HTMLDivElement>(enabled, { toScreenBottom });
  return (
    <div ref={fill.ref} data-testid="box" style={{ marginBottom: '4px' }}>
      {fill.room === null ? 'none' : String(fill.room)}
    </div>
  );
}

/** The shell (`#main`, 48px under the page) around a card with a 1px border and 10px padding below. */
function Page({ children }: { children: React.ReactNode }) {
  return (
    <main id="main" style={{ paddingBottom: '48px' }}>
      <div {...{ [PAGE_CONTENT_ATTR]: 'true' }}>
        <div style={{ paddingBottom: '10px', borderBottom: '1px solid' }}>{children}</div>
      </div>
    </main>
  );
}

describe('useViewportFill', () => {
  let top = 200;
  let phone = false;

  beforeEach(() => {
    top = 200;
    phone = false;
    vi.spyOn(HTMLElement.prototype, 'getBoundingClientRect').mockImplementation(function (this: HTMLElement) {
      return { top: this.dataset.testid === 'box' ? top : 0 } as DOMRect;
    });
    Object.defineProperty(window, 'innerHeight', { configurable: true, value: 800 });
    vi.stubGlobal('matchMedia', (query: string) => ({
      matches: !phone,
      media: query,
      addEventListener: () => {},
      removeEventListener: () => {},
    }));
  });

  afterEach(() => {
    vi.restoreAllMocks();
    vi.unstubAllGlobals();
  });

  it('gives the room from the box to the window bottom, less everything that sits below it', () => {
    render(
      <Page>
        <Box />
      </Page>,
    );
    // 800 − 200 (top) − 48 (shell) − 10 − 1 (card padding, border) − 4 (own margin)
    expect(screen.getByTestId('box')).toHaveTextContent('537');
  });

  it('gives none when the room is too small to be worth a box of its own', () => {
    top = 500;
    render(
      <Page>
        <Box />
      </Page>,
    );
    expect(screen.getByTestId('box')).toHaveTextContent('none');
  });

  it('to the screen bottom: only the shell counts, what follows is reached by scrolling the page', () => {
    render(
      <Page>
        <Box toScreenBottom />
      </Page>,
    );
    expect(screen.getByTestId('box')).toHaveTextContent('552');
  });

  it('gives none on a phone, however much room there is', () => {
    phone = true;
    render(
      <Page>
        <Box />
      </Page>,
    );
    expect(screen.getByTestId('box')).toHaveTextContent('none');
  });

  it('gives none outside the app shell or when turned off', () => {
    const { unmount } = render(<Box />);
    expect(screen.getByTestId('box')).toHaveTextContent('none');
    unmount();

    render(
      <Page>
        <Box enabled={false} />
      </Page>,
    );
    expect(screen.getByTestId('box')).toHaveTextContent('none');
  });
});
