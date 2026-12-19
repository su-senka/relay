import { useEffect, useRef } from 'react';
import { useBlocker } from 'react-router';
import { ConfirmDialog } from '../components/ConfirmDialog';

/**
 * Asks before throwing work away: leaving the page inside the app shows "Discard changes?",
 * closing or reloading the tab gets the browser's own prompt. Call `allowLeave()` right before a
 * navigation that is the result of saving, so the save itself is never questioned.
 */
export function useUnsavedChanges(dirty: boolean) {
  const leaving = useRef(false);

  const blocker = useBlocker(
    ({ currentLocation, nextLocation }) =>
      dirty && !leaving.current && currentLocation.pathname !== nextLocation.pathname,
  );

  useEffect(() => {
    if (!dirty) return;
    const onBeforeUnload = (e: BeforeUnloadEvent) => e.preventDefault();
    window.addEventListener('beforeunload', onBeforeUnload);
    return () => window.removeEventListener('beforeunload', onBeforeUnload);
  }, [dirty]);

  const dialog = (
    <ConfirmDialog
      open={blocker.state === 'blocked'}
      title="Discard changes?"
      text="Changes you haven't saved will be lost."
      confirmLabel="Discard"
      cancelLabel="Keep editing"
      onConfirm={() => blocker.proceed?.()}
      onClose={() => blocker.reset?.()}
    />
  );

  return {
    dialog,
    allowLeave: () => {
      leaving.current = true;
    },
    /** A save failed: changes are still unsaved, so guard them again. */
    guardAgain: () => {
      leaving.current = false;
    },
  };
}
