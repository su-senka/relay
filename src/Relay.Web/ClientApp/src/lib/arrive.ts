/**
 * A file landing in a list: it drops in from above with a spring, a little after the one before
 * it, and folds away when it leaves. Reduce Motion (MotionConfig in App) makes it appear at once.
 */
export const arrive = (index: number) =>
  (({
    layout: 'position',
    initial: { opacity: 0, y: -18, scale: 0.97 },
    animate: { opacity: 1, y: 0, scale: 1 },
    exit: { opacity: 0, scale: 0.97, transition: { duration: 0.15 } },
    transition: { type: 'spring', stiffness: 420, damping: 28, delay: Math.min(index, 6) * 0.05 }
  }) as const);
