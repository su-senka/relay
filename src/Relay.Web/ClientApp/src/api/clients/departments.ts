import { http } from '../http';
import type { CreateDepartmentRequest, CreateDepartmentResponse, GetDepartmentByCodeResponse, DepartmentResponse } from '../contracts';

const base = '/api/v1/departments';

export const departmentsApi = {
  getByCode: (departmentCode: number) => http.get<GetDepartmentByCodeResponse>(`${base}/code/${departmentCode}`),

  /** The person's department, or null while they have none. */
  ofUser: (personGuid: string) =>
    http.get<{ department: DepartmentResponse | null }>(`${base}/users/${encodeURIComponent(personGuid)}/department`),

  isDepartmentAdmin: async (departmentId: number, personGuid: string) =>
    (await http.get<{ isDepartmentAdmin: boolean }>(`${base}/${departmentId}/admins/${personGuid}`)).isDepartmentAdmin,

  isAnyAdmin: (guid: string) =>
    http.get<{ isAnyDepartmentAdmin: boolean }>(`${base}/admins/${encodeURIComponent(guid)}`),

  /** Every department the caller may pick, by code. Not a search: it is outside the search rate limit. */
  all: async (): Promise<DepartmentResponse[]> => {
    const resp = await http.get<{ departments: DepartmentResponse[] }>(base);
    return resp.departments.slice().sort((a, b) => a.code - b.code);
  },

  create: (request: CreateDepartmentRequest) => http.post<CreateDepartmentResponse>(base, request),

  /** Name, abbreviation and the whole admin set in one save; the code never changes. */
  update: (departmentId: number, request: { departmentName: string; abbreviation: string; adminGuids: string[] }) =>
    http.put<void>(`${base}/${departmentId}`, request),
};
