import { plural } from './plural';

/**
 * Above this many sub-assignments a list stops growing the page and scrolls in its own box. First-
 * and second-level assignments commonly have hundreds of children; up to here the list reads at a
 * glance.
 */
export const LONG_LIST_AFTER = 20;

export const subordinatesCount = (n: number) =>
  `${n} ${plural(n, ['sub-task', 'sub-tasks'])}`;
