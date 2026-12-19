import { http } from '../http';
import type { Team, TeamSummary } from '../contracts';

const base = '/api/v1/teams';

/** "Teams". */
export const teamsApi = {
  /** The department's teams the caller sees: all of them for its people, else only their own. */
  forDepartment: (departmentId: number) => http.get<TeamSummary[]>(`${base}?departmentId=${departmentId}`),
  get: (id: number, year: number) => http.get<Team>(`${base}/${id}?year=${year}`),
  ofPerson: (guid: string) => http.get<TeamSummary[]>(`${base}/of-person/${encodeURIComponent(guid)}`),
  create: (departmentId: number, name: string, description: string | null, memberGuids: string[]) =>
    http.post<{ id: number }>(base, { departmentId, name, description, memberGuids }),
  /** Name, description and exactly these members, in one save. */
  update: (id: number, name: string, description: string | null, memberGuids: string[]) =>
    http.put<void>(`${base}/${id}`, { name, description, memberGuids }),
  remove: (id: number) => http.delete<void>(`${base}/${id}`),
};
