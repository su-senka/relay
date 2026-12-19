import { http } from '../http';
import type { MyWork } from '../contracts';

/** My work. */
export const myWorkApi = {
  get: (year: number) => http.get<MyWork>(`/api/v1/my-work?year=${year}`),
};
