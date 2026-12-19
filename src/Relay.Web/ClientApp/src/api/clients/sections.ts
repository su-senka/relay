import { http } from '../http';
import type { SectionStatisticsRequest, SectionStatisticsResponse } from '../contracts';

const base = '/api/v1/sections';

export const sectionsApi = {
  statistics: (request: SectionStatisticsRequest) =>
    http.post<SectionStatisticsResponse>(`${base}/statistics`, request),
};
