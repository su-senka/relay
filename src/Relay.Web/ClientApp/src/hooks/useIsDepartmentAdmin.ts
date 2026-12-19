import { useQuery } from '@tanstack/react-query';
import { departmentsApi } from '../api/clients/departments';
import { useUser } from '../auth/useUser';
import { useChosenDepartment } from '../context/department';


export function useIsDepartmentAdmin() {
  const { data: user } = useUser();
  const { data: department } = useChosenDepartment();

  return useQuery({
    queryKey: ['departments', 'is-admin', department?.id, user?.id],
    queryFn: async () => {
      if (user?.isSuperAdmin) return true;
      return departmentsApi.isDepartmentAdmin(department!.id, user!.id!);
    },
    enabled: department !== undefined && !!user?.id,
    staleTime: 5 * 60_000,
  });
}
