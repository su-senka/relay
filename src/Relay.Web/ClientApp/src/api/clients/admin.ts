import { http } from '../http';
import type { CreateReservationRequest, GetDepartmentByIdResponse, ReservationItem } from '../contracts';



export const categoriesAdminApi = {
  add: (name: string, departmentId: number) => http.post<void>('/api/v1/categories', { name, departmentId }),

  update: (id: number, name: string, departmentId: number) =>
    http.put<void>(`/api/v1/categories/${id}`, { id, name, departmentId }),

  remove: (id: number) => http.delete<void>(`/api/v1/categories/${id}`),

  hasAssignments: async (id: number) =>
    (await http.get<{ hasAssignments: boolean }>(`/api/v1/categories/${id}/has-assignments`)).hasAssignments,
};

export const sectionsAdminApi = {
  create: (name: string, departmentId: number) => http.post<void>('/api/v1/sections', { name, departmentId }),

  update: (id: number, name: string) => http.put<void>(`/api/v1/sections/${id}`, { id, name }),

  remove: (id: number) => http.delete<void>(`/api/v1/sections/${id}`),

  hasAssignments: async (id: number) =>
    (await http.get<{ hasAssignments: boolean }>(`/api/v1/sections/${id}/has-assignments`)).hasAssignments,
};

export const positionsAdminApi = {
  add: (request: { abbreviation: string; positionName: string; managerGuid: string; departmentId: number }) =>
    http.post<void>('/api/v1/positions', request),

  update: (id: number, request: { abbreviation: string; positionName: string; managerGuid: string }) =>
    http.put<void>(`/api/v1/positions/${id}`, { id, ...request }),

  remove: (id: number) => http.delete<void>(`/api/v1/positions/${id}`),

  hasAssignments: async (id: number) =>
    (await http.get<{ hasAssignments: boolean }>(`/api/v1/positions/${id}/has-assignments`)).hasAssignments,
};

export const reservationsApi = {
  list: async (departmentId: number, year: number) =>
    (await http.get<{ reservations: ReservationItem[] }>(`/api/v1/reservations?departmentId=${departmentId}&year=${year}`))
      .reservations,

  create: (request: CreateReservationRequest) => http.post<void>('/api/v1/reservations', request),

  update: (guid: string, request: { ownerGuid: string; note: string }) => http.put<void>(`/api/v1/reservations/${guid}`, request),

  remove: (guid: string) => http.delete<void>(`/api/v1/reservations/${guid}`),
};

export const departmentAdminsApi = {
  getDepartment: (departmentId: number) => http.get<GetDepartmentByIdResponse>(`/api/v1/departments/${departmentId}`),

  addAdmin: (departmentId: number, personGuid: string) =>
    http.post<void>(`/api/v1/departments/${departmentId}/admins`, { personGuid, departmentId }),

  removeAdmin: (departmentId: number, personGuid: string) =>
    http.delete<void>(`/api/v1/departments/${departmentId}/admins/${encodeURIComponent(personGuid)}`),

  members: (departmentId: number) => http.get<DepartmentMember[]>(`/api/v1/departments/${departmentId}/members`),
};

export interface DepartmentMember {
  guid: string;
  displayName: string;
  email: string;
  isAdmin: boolean;
}

/** Department membership is kept in the app: null takes the person out of theirs. */
export const personDepartmentApi = {
  set: (personGuid: string, departmentId: number | null) =>
    http.put<void>(`/api/v1/people/${encodeURIComponent(personGuid)}/department`, { departmentId }),
};
