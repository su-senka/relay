import { beforeEach, describe, expect, it, vi } from 'vitest';
import { render, screen } from '@testing-library/react';
import { ThemeProvider } from '@mui/material';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { MemoryRouter } from 'react-router';
import { buildTheme } from '../theme';
import { ManualPage } from './ManualPage';

const mocks = vi.hoisted(() => ({ info: vi.fn() }));

vi.mock('../api/clients/manual', async (importOriginal) => ({
  ...(await importOriginal<typeof import('../api/clients/manual')>()),
  manualApi: { info: mocks.info, upload: vi.fn(), remove: vi.fn() },
}));

function renderPage() {
  render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      <ThemeProvider theme={buildTheme('light')}>
        <MemoryRouter>
          <ManualPage />
        </MemoryRouter>
      </ThemeProvider>
    </QueryClientProvider>,
  );
}

beforeEach(() => {
  mocks.info.mockReset();
});

describe('ManualPage', () => {
  it('says so when no manual is uploaded, and frames nothing', async () => {
    mocks.info.mockResolvedValue({ exists: false, sizeBytes: null, uploadedUtc: null });
    renderPage();

    expect(await screen.findByText('No manual yet')).toBeInTheDocument();
    expect(screen.queryByTitle('Manual')).not.toBeInTheDocument();
  });

  it('frames the PDF from a real URL (not a blob), with a download', async () => {
    mocks.info.mockResolvedValue({ exists: true, sizeBytes: 10, uploadedUtc: '2026-12-02T10:00:00Z' });
    renderPage();

    const frame = await screen.findByTitle('Manual');
    expect(frame.getAttribute('src')).toBe('/manual.pdf?v=2026-12-02T10%3A00%3A00Z');
    expect(screen.getByRole('heading', { name: 'Manual' })).toBeInTheDocument();
    const download = screen.getByRole('link', { name: 'Download PDF' });
    expect(download).toHaveAttribute('download', 'Manual.pdf');
    expect(download.getAttribute('href')).toBe(frame.getAttribute('src'));
  });
});
