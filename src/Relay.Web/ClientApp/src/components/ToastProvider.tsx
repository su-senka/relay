import { cloneElement, useEffect, useMemo, useRef, useState, type CSSProperties, type ReactElement, type ReactNode, type Ref } from 'react';
import CloseRoundedIcon from '@mui/icons-material/CloseRounded';
import { Box, Button, IconButton, Snackbar, SnackbarContent, useTheme } from '@mui/material';
import type { TransitionProps } from '@mui/material/transitions';
import { ToastContext, type ToastAction, type ToastApi } from '../context/toast';
import { dataPalette } from '../theme/tokens';

interface ToastState {
  id: number;
  message: string;
  kind: 'info' | 'error';
  action?: ToastAction;
}

let nextId = 1;

/**
 * The toast rises in with a fade, a slight blur and scale, and sinks back the same way, quicker
 * (after transitions.dev "Toast open/close"). Snackbar only needs to hear when it has entered and
 * when it is gone; Reduce Motion shortens the transition, the wait for `onExited` stays.
 */
function ToastTransition({
  in: open,
  onEnter,
  onExited,
  children,
}: TransitionProps & { children: ReactElement<{ style?: CSSProperties; ref?: Ref<HTMLElement> }> }) {
  const { curve, duration } = useTheme().app.motion;
  const node = useRef<HTMLElement>(null);
  // Snackbar hands over new callbacks on every render; the transition only follows `open`.
  const callbacks = useRef({ onEnter, onExited });
  useEffect(() => {
    callbacks.current = { onEnter, onExited };
  });
  const [entered, setEntered] = useState(false);
  const shown = Boolean(open) && entered;

  useEffect(() => {
    if (open) {
      if (node.current) callbacks.current.onEnter?.(node.current, true);
      // Two frames: the first paints the closed pose, so the second has something to travel from.
      let second = 0;
      const first = requestAnimationFrame(() => {
        second = requestAnimationFrame(() => setEntered(true));
      });
      return () => {
        cancelAnimationFrame(first);
        cancelAnimationFrame(second);
      };
    }
    const done = setTimeout(() => {
      setEntered(false);
      if (node.current) callbacks.current.onExited?.(node.current);
    }, duration.toastOut);
    return () => clearTimeout(done);
  }, [open, duration.toastOut]);

  const timing = (ms: number) =>
    ['opacity', 'transform', 'filter'].map((p) => `${p} ${ms}ms ${curve.settle}`).join(', ');
  return cloneElement(children, {
    ref: node,
    style: {
      ...children.props.style,
      opacity: shown ? 1 : 0,
      transform: shown ? 'none' : 'translateY(1rem) scale(0.97)',
      filter: shown ? 'none' : 'blur(2px)',
      transition: timing(shown ? duration.toastIn : duration.toastOut),
    },
  });
}

/**
 * The one place a result is announced. A new toast replaces the current one; it has a close
 * button because a message that disappears on a timer is gone for people who need longer to read
 * it (accessibility.md, Cognitive). Errors stay twice as long and are announced assertively, and
 * so does a toast with an action, so there is time to take it.
 */
export function ToastProvider({ children }: { children: ReactNode }) {
  const [toast, setToast] = useState<ToastState | null>(null);
  // Which toast is open, by id, not a plain flag: the previous toast's auto-hide (or the end of its
  // fade) can fire after a new toast was raised but before it rendered, and must close or clear only
  // itself. With a flag it closed the new one, which then never showed (E2E admin.ui on GitHub).
  const [openId, setOpenId] = useState<number | null>(null);

  const api = useMemo(() => {
    const show = (kind: ToastState['kind']) => (message: string, options?: { action?: ToastAction }) => {
      const id = nextId++;
      setToast({ id, message, kind, action: options?.action });
      setOpenId(id);
    };
    return Object.assign(show('info'), { error: show('error') }) as ToastApi;
  }, []);

  const id = toast?.id ?? null;
  /** Closes this render's toast only; a newer one raised meanwhile stays open. */
  const close = () => setOpenId((current) => (current === id ? null : current));
  return (
    <ToastContext.Provider value={api}>
      {children}
      <Snackbar
        key={id ?? undefined}
        open={id !== null && openId === id}
        autoHideDuration={toast?.kind === 'error' || toast?.action ? 8000 : 4000}
        onClose={(_, reason) => {
          if (reason !== 'clickaway') close();
        }}
        slots={{ transition: ToastTransition }}
        slotProps={{ transition: { onExited: () => setToast((current) => (current?.id === id ? null : current)) } }}
        anchorOrigin={{ vertical: 'bottom', horizontal: 'center' }}
      >
        <SnackbarContent
          role={toast?.kind === 'error' ? 'alert' : 'status'}
          message={
            <Box sx={{ display: 'flex', alignItems: 'center', gap: 1.25 }}>
              {toast?.kind === 'error' && (
                // The toast is dark in both modes, so the dot uses the dark-mode hue (6.1:1 on it).
                <Box
                  aria-hidden
                  sx={{ width: 8, height: 8, flexShrink: 0, borderRadius: '50%', bgcolor: dataPalette.dark.danger }}
                />
              )}
              {toast?.message}
            </Box>
          }
          action={
            <>
              {toast?.action && (
                <Button
                  size="small"
                  color="inherit"
                  onClick={() => {
                    close();
                    toast.action!.onClick();
                  }}
                  sx={{ fontWeight: 600 }}
                >
                  {toast.action.label}
                </Button>
              )}
              <IconButton size="small" color="inherit" aria-label="Close" onClick={close}>
                <CloseRoundedIcon fontSize="small" />
              </IconButton>
            </>
          }
        />
      </Snackbar>
    </ToastContext.Provider>
  );
}
