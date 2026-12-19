import {
  AssignmentParticipation,
  type AssignmentStateFilter,
  type PersonalAssignmentsCounts,
  type PersonalPick,
} from '../api/contracts';

/** One role's tasks by state. States are disjoint, so the five add up to `total`. */
export interface ParticipationCounts {
  total: number;
  ongoing: number;
  inReview: number;
  overdue: number;
  completed: number;
  canceled: number;
}

/** Personal view's role tiles, in reading order. */
export const participationCards: { participation: AssignmentParticipation | null; title: string }[] = [
  { participation: null, title: 'All' },
  { participation: AssignmentParticipation.Responsible, title: 'Solver' },
  { participation: AssignmentParticipation.Coworking, title: 'Coworker' },
  { participation: AssignmentParticipation.Informed, title: 'Informed' },
  { participation: AssignmentParticipation.Owner, title: 'Responsible' },
  { participation: AssignmentParticipation.Created, title: 'Created' },
];

const prefixes = {
  [AssignmentParticipation.Responsible]: 'responsible',
  [AssignmentParticipation.Coworking]: 'coworking',
  [AssignmentParticipation.Informed]: 'informed',
  [AssignmentParticipation.Owner]: 'owner',
  [AssignmentParticipation.Created]: 'created',
} as const;

export function countsFor(
  counts: PersonalAssignmentsCounts,
  participation: AssignmentParticipation | null,
): ParticipationCounts {
  if (participation === null) {
    return {
      total: counts.totalCount,
      ongoing: counts.totalOngoing,
      inReview: counts.totalInReview,
      overdue: counts.totalOverdue,
      completed: counts.totalCompleted,
      canceled: counts.totalCanceled,
    };
  }
  const p = prefixes[participation];
  return {
    total: counts[`${p}TotalCount`],
    ongoing: counts[`${p}OngoingCount`],
    inReview: counts[`${p}InReviewCount`],
    overdue: counts[`${p}OverdueCount`],
    completed: counts[`${p}CompletedCount`],
    canceled: counts[`${p}CanceledCount`],
  };
}

export const isPicked = (picks: PersonalPick[], participation: AssignmentParticipation | null, state: AssignmentStateFilter | null) =>
  picks.some((p) => p.participation === participation && p.state === state);

/**
 * Clicking a tile's total or one of its state rows: picks it, or drops it when it was picked.
 * A total and its own rows are redundant together, so picking one drops the other. "All"'s total
 * is no pick at all: it clears them.
 */
export function togglePick(picks: PersonalPick[], pick: PersonalPick): PersonalPick[] {
  if (pick.participation === null && pick.state === null) return [];
  if (isPicked(picks, pick.participation, pick.state))
    return picks.filter((p) => p.participation !== pick.participation || p.state !== pick.state);
  const sameTile = (p: PersonalPick) =>
    p.participation === pick.participation && (pick.state === null ? true : p.state === null);
  return [...picks.filter((p) => !sameTile(p)), pick];
}
