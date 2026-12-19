import { AssignmentParticipation, type PersonalAssignmentsCounts } from '../api/contracts';
import type { ParticipationCounts } from '../components/ParticipationCard';


export const participationCards: { participation: AssignmentParticipation | null; title: string }[] = [
  { participation: null, title: 'Vše' },
  { participation: AssignmentParticipation.Responsible, title: 'Odpovědný' },
  { participation: AssignmentParticipation.Coworking, title: 'Součinnost' },
  { participation: AssignmentParticipation.Informed, title: 'Informován' },
  { participation: AssignmentParticipation.Created, title: 'Vytvořené' },
];

export function countsFor(
  counts: PersonalAssignmentsCounts,
  participation: AssignmentParticipation | null,
): ParticipationCounts {
  switch (participation) {
    case AssignmentParticipation.Responsible:
      return {
        total: counts.responsibleTotalCount,
        ongoing: counts.responsibleOngoingCount,
        overdue: counts.responsibleOverdueCount,
        completed: counts.responsibleCompletedCount,
        canceled: counts.responsibleCanceledCount,
      };
    case AssignmentParticipation.Coworking:
      return {
        total: counts.coworkingTotalCount,
        ongoing: counts.coworkingOngoingCount,
        overdue: counts.coworkingOverdueCount,
        completed: counts.coworkingCompletedCount,
        canceled: counts.coworkingCanceledCount,
      };
    case AssignmentParticipation.Informed:
      return {
        total: counts.informedTotalCount,
        ongoing: counts.informedOngoingCount,
        overdue: counts.informedOverdueCount,
        completed: counts.informedCompletedCount,
        canceled: counts.informedCanceledCount,
      };
    case AssignmentParticipation.Created:
      return {
        total: counts.createdTotalCount,
        ongoing: counts.createdOngoingCount,
        overdue: counts.createdOverdueCount,
        completed: counts.createdCompletedCount,
        canceled: counts.createdCanceledCount,
      };
    default:
      return {
        total: counts.totalCount,
        ongoing: counts.totalOngoing,
        overdue: counts.totalOverdue,
        completed: counts.totalCompleted,
        canceled: counts.totalCanceled,
      };
  }
}
