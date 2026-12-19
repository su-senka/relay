import { describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router';
import { ThemeProvider } from '@mui/material';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { ListAssignmentsSortField } from '../../api/contracts';
import { ToastProvider } from '../../components/ToastProvider';
import { buildTheme } from '../../theme';
import { AssignmentTable } from './AssignmentTable';

function renderTable(onSort = vi.fn()) {
  const ui = (
    <QueryClientProvider client={new QueryClient()}>
      <ThemeProvider theme={buildTheme('light')}>
        <ToastProvider>
          <MemoryRouter>
            <AssignmentTable
              rows={[]}
              flat={false}
              sort={{ sortBy: ListAssignmentsSortField.Code, sortDescending: false, onSort }}
              selectionMode={false}
              selected={new Set()}
              onToggleAll={() => {}}
              actions={{ onOpen: vi.fn(), onOpenFull: vi.fn(), onSelectClick: vi.fn(), isPinned: () => false, onTogglePin: vi.fn() }}
            />
          </MemoryRouter>
        </ToastProvider>
      </ThemeProvider>
    </QueryClientProvider>
  );
  return { ...render(ui), onSort };
}

const handle = () => screen.getByRole('separator', { name: 'Column width Number' });
// The width comes from an emotion class, not an inline style.
const width = () => getComputedStyle(handle().closest('th') as HTMLElement).width;

describe('AssignmentTable column resizing', () => {
  it('arrows widen the column by 0.5 rem and a double-click restores the default', () => {
    renderTable();
    expect(width()).toBe('8rem');
    handle().focus();
    for (let i = 0; i < 3; i++) fireEvent.keyDown(handle(), { key: 'ArrowRight' });
    expect(width()).toBe('9.5rem');
    expect(handle().getAttribute('aria-valuenow')).toBe('9.5');
    fireEvent.doubleClick(handle());
    expect(width()).toBe('8rem');
  });

  it('clamps to 4 to 40 rem', () => {
    renderTable();
    for (let i = 0; i < 20; i++) fireEvent.keyDown(handle(), { key: 'ArrowLeft' });
    expect(width()).toBe('4rem');
  });

  it('does not remember the width after the table is unmounted', () => {
    const first = renderTable();
    fireEvent.keyDown(handle(), { key: 'ArrowRight' });
    expect(width()).toBe('8.5rem');
    first.unmount();
    renderTable();
    expect(width()).toBe('8rem');
  });

  it('clicking or pressing the handle does not sort', () => {
    const { onSort } = renderTable();
    fireEvent.pointerDown(handle());
    fireEvent.click(handle());
    expect(onSort).not.toHaveBeenCalled();
  });
});
