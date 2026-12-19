import { createContext, useContext } from 'react';
import type { DepartmentResponse } from '../api/contracts';

export interface DepartmentContextValue {
  department: DepartmentResponse | undefined;
  setDepartment: (department: DepartmentResponse) => void;
  canChange: boolean;
  allDepartments: DepartmentResponse[];
  /** Signed in, in no department and administering none: limited to what they are involved in. */
  noDepartment?: boolean;
}

export const DepartmentContext = createContext<DepartmentContextValue>({
  department: undefined,
  setDepartment: () => {},
  canChange: false,
  allDepartments: [],
  noDepartment: false,
});


export function useChosenDepartment() {
  const { department, noDepartment } = useContext(DepartmentContext);
  return { data: department, isPending: department === undefined && !noDepartment };
}

export function useDepartmentContext() {
  return useContext(DepartmentContext);
}
