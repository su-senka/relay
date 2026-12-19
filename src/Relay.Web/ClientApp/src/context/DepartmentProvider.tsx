import { useEffect, useMemo, useRef, useState, type ReactNode } from 'react';
import { useQuery } from '@tanstack/react-query';
import { departmentsApi } from '../api/clients/departments';
import type { DepartmentResponse } from '../api/contracts';
import { useUser } from '../auth/useUser';
import { useMyDepartment } from '../hooks/useMyDepartment';
import { DepartmentContext } from './department';

const storageKey = 'relay.chosenDepartment';

export function DepartmentProvider({ children }: { children: ReactNode }) {
  const { data: user } = useUser();
  const { data: ownDepartment } = useMyDepartment();
  const [chosenDepartment, setChosenDepartmentState] = useState<DepartmentResponse | undefined>(undefined);
  const initialized = useRef(false);

  const isAnyAdminQuery = useQuery({
    queryKey: ['departments', 'is-any-admin', user?.id],
    queryFn: () => departmentsApi.isAnyAdmin(user!.id!),
    enabled: !!user?.id,
    staleTime: 5 * 60_000,
  });

  const canChange = (user?.isSuperAdmin || isAnyAdminQuery.data?.isAnyDepartmentAdmin) ?? false;

  const allDepartmentsQuery = useQuery({
    queryKey: ['departments', 'all'],
    queryFn: departmentsApi.searchAll,
    enabled: canChange,
    staleTime: 5 * 60_000,
  });

  const allDepartments = useMemo(() => allDepartmentsQuery.data ?? [], [allDepartmentsQuery.data]);

  useEffect(() => {
    if (!ownDepartment || initialized.current) return;
    
    if (canChange && !allDepartmentsQuery.isSuccess) return;

    const storedId = Number(window.localStorage.getItem(storageKey));
    const restoredDepartment = canChange && storedId ? allDepartments.find((u) => u.id === storedId) : undefined;

    setChosenDepartmentState(restoredDepartment ?? ownDepartment);
    initialized.current = true;
  }, [ownDepartment, canChange, allDepartments, allDepartmentsQuery.isSuccess]);

  const setDepartment = (department: DepartmentResponse) => {
    window.localStorage.setItem(storageKey, String(department.id));
    setChosenDepartmentState(department);
  };

  const value = useMemo(
    () => ({ department: chosenDepartment, setDepartment, canChange, allDepartments }),
    [chosenDepartment, canChange, allDepartments],
  );

  return <DepartmentContext.Provider value={value}>{children}</DepartmentContext.Provider>;
}
