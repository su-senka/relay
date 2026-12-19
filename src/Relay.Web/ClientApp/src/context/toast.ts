import { createContext, useContext } from 'react';

/** A way back from what just happened: "Undo" after a removal, instead of asking first. */
export interface ToastAction {
  label: string;
  onClick: () => void;
}

export interface ToastApi {
  /** A result the person asked for: "Task pinned." */
  (message: string, options?: { action?: ToastAction }): void;
  /** Something failed. Stays longer, and says so in words, not only in color. */
  error: (message: string) => void;
}

const noop = Object.assign(() => {}, { error: () => {} }) as ToastApi;

export const ToastContext = createContext<ToastApi>(noop);

export function useToast() {
  return useContext(ToastContext);
}
