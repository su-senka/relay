import { afterEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen } from '@testing-library/react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { peopleApi, type PersonContact } from '../api/clients/people';
import { PersonHover } from './PersonHover';

const contact = (over: Partial<PersonContact> = {}): PersonContact => ({
  guid: 'g1',
  displayName: 'Sam Carter',
  email: 'sam@example.com',
  ...over,
});

const renderHover = () =>
  render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      <PersonHover guid="g1" displayName="Sam Carter">
        Sam Carter
      </PersonHover>
    </QueryClientProvider>,
  );

afterEach(() => {
  vi.restoreAllMocks();
  // @ts-expect-error jsdom has no matchMedia; remove the test's stub again.
  delete window.matchMedia;
});

/** jsdom has no matchMedia: claim a device with (or, for touch, without) hover. */
const mockHover = (hover: boolean) => {
  window.matchMedia = ((query: string) => ({
    matches: query === '(hover: none)' ? !hover : false,
    media: query,
    addEventListener: () => {},
    removeEventListener: () => {},
    addListener: () => {},
    removeListener: () => {},
    onchange: null,
    dispatchEvent: () => false,
  })) as unknown as typeof window.matchMedia;
};

describe('PersonHover', () => {
  it('makes no request before hover, then links the e-mail', async () => {
    const spy = vi.spyOn(peopleApi, 'contact').mockResolvedValue(contact());
    renderHover();
    expect(spy).not.toHaveBeenCalled();

    fireEvent.mouseOver(screen.getByText('Sam Carter'));

    expect(await screen.findByRole('link', { name: 'sam@example.com' }, { timeout: 2000 }))
      .toHaveAttribute('href', 'mailto:sam@example.com');
    expect(spy).toHaveBeenCalledTimes(1);
  });

  it('on touch, a tap opens the card and does not reach the row behind it', async () => {
    mockHover(false);
    const spy = vi.spyOn(peopleApi, 'contact').mockResolvedValue(contact());
    const rowClick = vi.fn();
    render(
      <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
        <div onClick={rowClick}>
          <PersonHover guid="g1" displayName="Sam Carter">
            Sam Carter
          </PersonHover>
        </div>
      </QueryClientProvider>,
    );
    expect(spy).not.toHaveBeenCalled();

    fireEvent.click(screen.getByRole('button', { name: 'Sam Carter' }));

    const mail = await screen.findByRole('link', { name: 'sam@example.com' });
    expect(spy).toHaveBeenCalledTimes(1);
    // jsdom cannot follow a mailto: link: cancel the default action in the capture phase.
    const cancel = (e: Event) => e.preventDefault();
    document.addEventListener('click', cancel, true);
    fireEvent.click(mail);
    document.removeEventListener('click', cancel, true);
    expect(rowClick).not.toHaveBeenCalled();
  });

  it('on a hover device the name is not a button', () => {
    mockHover(true);
    renderHover();
    expect(screen.queryByRole('button')).toBeNull();
  });
});
