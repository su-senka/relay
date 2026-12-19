import { http } from '../http';
import type { CreateDepartmentRequest, CreateDepartmentResponse, GetDepartmentByCodeResponse, DepartmentResponse } from '../contracts';

const base = '/api/v1/departments';

export const departmentsApi = {
  getByCode: (departmentCode: number) => http.get<GetDepartmentByCodeResponse>(`${base}/code/${departmentCode}`),

  getUsersDepartment: (personGuid: string) =>
    http.get<{ department: DepartmentResponse | null }>(`${base}/users/${encodeURIComponent(personGuid)}/department`),

  isDepartmentAdmin: async (departmentId: number, personGuid: string) =>
    (await http.get<{ isDepartmentAdmin: boolean }>(`${base}/${departmentId}/admins/${personGuid}`)).isDepartmentAdmin,

  isAnyAdmin: (guid: string) =>
    http.get<{ isAnyDepartmentAdmin: boolean }>(`${base}/admins/${encodeURIComponent(guid)}`),

  
  searchAll: async (): Promise<DepartmentResponse[]> => {
    const resp = await http.get<{ departments: DepartmentResponse[] }>(
      `${base}/search?value=_&autoCompleteAmount=999`,
    );
    return resp.departments.slice().sort((a, b) => a.code - b.code);
  },

  create: (request: CreateDepartmentRequest) => http.post<CreateDepartmentResponse>(base, request),
};
