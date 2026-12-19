import { beforeEach, describe, expect, it, vi } from 'vitest';
import { act, fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { MemoryRouter } from 'react-router';
import { ThemeProvider } from '@mui/material';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { buildTheme } from '../theme';
import { useToast } from '../context/toast';
import { ConfirmDialog } from './ConfirmDialog';
import { DeputyDialog } from './DeputyDialog';
import { FormDialog } from './FormDialog';
import { NotificationsMenu } from './NotificationsMenu';
import { ToastProvider } from './ToastProvider';

const mocks = vi.hoisted(() => ({
  getDeputy: vi.fn(),
  setDeputy: vi.fn(),
  markRead: vi.fn(),
  unread: [{ id: 3, type: 'CommentAdded', message: 'New comment', assignmentId: 9, createdAt: new Date().toISOString(), isRead: false }] as object[],
}));

vi.mock('../api/clients/lookups', () => ({
  peopleApi: { getDeputy: mocks.getDeputy, setDeputy: mocks.setDeputy },
}));
vi.mock('./SinglePersonPicker', () => ({
  SinglePersonPicker: ({ value }: { value: { displayName: string } | null }) => (
    <div data-testid="picked">{value?.displayName ?? 'nikdo'}</div>
  ),
}));
vi.mock('../hooks/useNotifications', () => ({
  useNotifications: () => ({
    data: { items: mocks.unread },
  }),
  useMarkNotificationRead: () => ({ mutate: mocks.markRead }),
}));

function wrap(node: React.ReactNode) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={client}>
      <ThemeProvider theme={buildTheme('light')}>
        <ToastProvider>
          <MemoryRouter>{node}</MemoryRouter>
        </ToastProvider>
      </ThemeProvider>
    </QueryClientProvider>,
  );
}

describe('toast', () => {
  function Trigger() {
    const toast = useToast();
    return (
      <>
        <button onClick={() => toast('Task pinned.')}>ok</button>
        <button onClick={() => toast.error("Couldn't save.")}>fail</button>
      </>
    );
  }

  it('announces a result politely and a failure assertively, with a close button', () => {
    wrap(<Trigger />);

    fireEvent.click(screen.getByText('ok'));
    expect(screen.getByRole('status')).toHaveTextContent('Task pinned.');

    fireEvent.click(screen.getByText('fail'));
    expect(screen.getByRole('alert')).toHaveTextContent("Couldn't save.");
    expect(screen.getByRole('button', { name: 'Close' })).toBeInTheDocument();
  });
});

describe('FormDialog', () => {
  it('submits on Enter because it is a real form', () => {
    const onSubmit = vi.fn();
    wrap(
      <FormDialog open title="New category" onSubmit={onSubmit} onClose={() => {}}>
        <input aria-label="Name" />
      </FormDialog>,
    );

    fireEvent.submit(screen.getByRole('dialog', { name: 'New category' }));
    expect(onSubmit).toHaveBeenCalledTimes(1);
  });

  it('does not submit while disabled or pending, and cannot be closed mid-save', () => {
    const onSubmit = vi.fn();
    const onClose = vi.fn();
    wrap(
      <FormDialog open title="Save" pending onSubmit={onSubmit} onClose={onClose}>
        <input aria-label="Name" />
      </FormDialog>,
    );

    fireEvent.submit(screen.getByRole('dialog'));
    fireEvent.keyDown(screen.getByRole('dialog'), { key: 'Escape' });
    expect(onSubmit).not.toHaveBeenCalled();
    expect(onClose).not.toHaveBeenCalled();
    expect(screen.getByRole('button', { name: 'Cancel' })).toBeDisabled();
  });
});

describe('ConfirmDialog', () => {
  it('puts the focus on the safe answer when the action is destructive', () => {
    wrap(<ConfirmDialog open title="Delete task" text="Are you sure?" onConfirm={() => {}} onClose={() => {}} />);

    expect(screen.getByRole('button', { name: 'Cancel' })).toHaveFocus();
    expect(screen.getByRole('dialog', { name: 'Delete task' })).toHaveAccessibleDescription('Are you sure?');
  });

  it('lets a caller rename Cancel when it would read like the confirm action', () => {
    wrap(
      <ConfirmDialog
        open
        title="Cancel reservation"
        text="Opravdu?"
        confirmLabel="Cancel reservation"
        cancelLabel="Keep"
        onConfirm={() => {}}
        onClose={() => {}}
      />,
    );

    expect(screen.getByRole('button', { name: 'Keep' })).toBeInTheDocument();
  });
});

describe('DeputyDialog', () => {
  beforeEach(() => {
    mocks.getDeputy.mockResolvedValue({ displayName: 'Dana Marsh', guid: 'g' });
    mocks.setDeputy.mockResolvedValue(undefined);
  });

  it('starts from what is saved after a deputy was removed, and says it was removed', async () => {
    const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
    const view = (open: boolean) => (
      <QueryClientProvider client={client}>
        <ThemeProvider theme={buildTheme('light')}>
          <ToastProvider>
            <DeputyDialog userGuid="me" open={open} onClose={() => {}} />
          </ToastProvider>
        </ThemeProvider>
      </QueryClientProvider>
    );
    const { rerender } = render(view(true));

    expect(await screen.findByText('Dana Marsh')).toBeInTheDocument();
    mocks.getDeputy.mockResolvedValue(null);
    fireEvent.click(screen.getByRole('button', { name: 'Remove deputy' }));

    await waitFor(() =>
      expect(mocks.setDeputy).toHaveBeenCalledWith({ delegatorGuid: 'me', newDeputy: null }),
    );
    expect(await screen.findByText('Deputy removed.')).toBeInTheDocument();

    await act(async () => rerender(view(false)));
    await act(async () => rerender(view(true)));
    expect(await screen.findByTestId('picked')).toHaveTextContent('nikdo');
  });
});

describe('NotificationsMenu', () => {
  it('keeps "mark as read" outside the row button: no button inside a button', () => {
    wrap(<NotificationsMenu />);
    fireEvent.click(screen.getByRole('button', { name: /^Notifications/ }));

    const dialog = screen.getByRole('dialog', { name: 'Notifications' });
    const markRead = within(dialog).getByRole('button', { name: 'Mark as read' });
    expect(markRead.parentElement?.closest('button, [role="button"]')).toBeNull();

    fireEvent.click(markRead);
    expect(mocks.markRead).toHaveBeenCalledWith(3);
  });

  it('names the task a notification is about, not only the mail subject, and shows the newest 20', () => {
    const at = new Date().toISOString();
    const subject = (code: string) => `Relay task ${code} - Sent back for rework`;
    mocks.unread = Array.from({ length: 25 }, (_, i) => ({
      id: 100 + i,
      type: 'AssignmentEdited',
      message: subject('1000 26 279'),
      assignmentId: 7,
      assignmentCode: '1000 26 279',
      assignmentName: i === 0 ? 'Annual budget plan' : `Task ${i}`,
      createdAt: at,
      isRead: false,
    }));
    wrap(<NotificationsMenu />);
    fireEvent.click(screen.getByRole('button', { name: /^Notifications/ }));

    const list = screen.getByRole('list', { name: 'Unread notifications' });
    const first = within(list).getAllByRole('link')[0];
    expect(first).toHaveTextContent('Sent back for rework');
    expect(first).toHaveTextContent('Annual budget plan');
    expect(first).toHaveTextContent('1000 26 279');
    expect(first).not.toHaveTextContent('Relay task');
    expect(within(list).getAllByRole('link')).toHaveLength(20);
    expect(within(list).getByText('25 unread, the newest 20 here.')).toBeInTheDocument();
  });
});
