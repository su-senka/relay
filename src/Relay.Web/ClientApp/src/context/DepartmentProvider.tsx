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
  const { data: ownDepartment, isSuccess: ownKnown } = useMyDepartment();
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
    queryFn: departmentsApi.all,
    enabled: canChange,
    staleTime: 5 * 60_000,
  });

  // The list holds only the departments the person administers, so a department admin's own department can be
  // missing and there would be no way back to it. Always add it.
  const allDepartments = useMemo(() => {
    const list = allDepartmentsQuery.data ?? [];
    if (!ownDepartment || list.some((u) => u.id === ownDepartment.id)) return list;
    return [...list, ownDepartment].sort((a, b) => a.code - b.code);
  }, [allDepartmentsQuery.data, ownDepartment]);

  useEffect(() => {
    if (initialized.current || !ownKnown || isAnyAdminQuery.isPending) return;

    // Wait for the list only while it loads: if it fails (a server error), start with the
    // person's own department instead of leaving every page loading for good.
    if (canChange && allDepartmentsQuery.isPending) return;

    const storedId = Number(window.localStorage.getItem(storageKey));
    const restoredDepartment = canChange && storedId ? allDepartments.find((u) => u.id === storedId) : undefined;

    // An admin who is in no department themselves starts in the first one they administer.
    const start = restoredDepartment ?? ownDepartment ?? (canChange ? allDepartments[0] : undefined);
    if (start) setChosenDepartmentState(start);
    initialized.current = true;
  }, [ownDepartment, ownKnown, canChange, isAnyAdminQuery.isPending, allDepartments, allDepartmentsQuery.isPending]);

  const noDepartment = ownKnown && !ownDepartment && !isAnyAdminQuery.isPending && !user?.isSuperAdmin
    && (!canChange || (!allDepartmentsQuery.isPending && allDepartments.length === 0));

  const setDepartment = (department: DepartmentResponse) => {
    window.localStorage.setItem(storageKey, String(department.id));
    setChosenDepartmentState(department);
  };

  const value = useMemo(
    () => ({ department: chosenDepartment, setDepartment, canChange, allDepartments, noDepartment }),
    [chosenDepartment, canChange, allDepartments, noDepartment],
  );

  return <DepartmentContext.Provider value={value}>{children}</DepartmentContext.Provider>;
}
