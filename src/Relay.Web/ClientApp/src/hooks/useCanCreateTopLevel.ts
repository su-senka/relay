import { useQuery } from '@tanstack/react-query';
import { assignmentsApi } from '../api/clients/assignments';
import { useUser } from '../auth/useUser';

/**
 * May the signed-in user create a top-level task? App admins, and the admins and position holders of their own
 * department, where the task lands. Everyone else creates only sub-tasks, so
 * "New task" is not offered to them, and the server refuses it anyway. Undefined while it is asked.
 */
export function useCanCreateTopLevel(): boolean | undefined {
  const { data: user } = useUser();
  const query = useQuery({
    // Not under 'assignments': every task mutation invalidates that, and this does not change with tasks.
    queryKey: ['permissions', 'can-create-top-level', user?.id],
    queryFn: assignmentsApi.canCreateTopLevel,
    enabled: !!user?.id && !user.isSuperAdmin,
    staleTime: 5 * 60_000,
  });
  // Undefined until known, so a page can wait rather than show a refusal that is about to flip.
  if (user?.isSuperAdmin) return true;
  return query.data;
}
