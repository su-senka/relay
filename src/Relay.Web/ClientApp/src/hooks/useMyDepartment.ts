import { useQuery } from '@tanstack/react-query';
import { departmentsApi } from '../api/clients/departments';
import { useUser } from '../auth/useUser';

// Department membership is kept in the app, not in the token, so ask the API.
export function useMyDepartment() {
  const { data: user } = useUser();
  const personId = user?.id ?? null;

  return useQuery({
    queryKey: ['departments', 'of-user', personId],
    queryFn: async () => (await departmentsApi.getUsersDepartment(personId!)).department ?? undefined,
    enabled: personId !== null,
    staleTime: 5 * 60_000,
  });
}
