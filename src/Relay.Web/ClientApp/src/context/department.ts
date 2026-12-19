import { createContext, useContext } from 'react';
import type { DepartmentResponse } from '../api/contracts';

export interface DepartmentContextValue {
  department: DepartmentResponse | undefined;
  setDepartment: (department: DepartmentResponse) => void;
  canChange: boolean;
  allDepartments: DepartmentResponse[];
}

export const DepartmentContext = createContext<DepartmentContextValue>({
  department: undefined,
  setDepartment: () => {},
  canChange: false,
  allDepartments: [],
});


export function useChosenDepartment() {
  const { department } = useContext(DepartmentContext);
  return { data: department, isPending: department === undefined };
}

export function useDepartmentContext() {
  return useContext(DepartmentContext);
}
