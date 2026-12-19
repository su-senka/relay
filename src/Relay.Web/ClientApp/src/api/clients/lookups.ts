import { ApiError, http } from '../http';
import type {
  CategoryLookup,
  SectionLookup,
  PositionLookup,
  PersonRef,
  SetDeputyRequest,
  TagLookup,
} from '../contracts';



export const categoriesApi = {
  forDepartment: async (departmentId: number) =>
    (await http.get<{ categories: CategoryLookup[] }>(`/api/v1/categories?departmentId=${departmentId}`)).categories,
};

export const sectionsLookupApi = {
  forDepartment: async (departmentId: number) =>
    (await http.get<{ sections: SectionLookup[] }>(`/api/v1/sections?departmentId=${departmentId}`)).sections,
};

export const tagsApi = {
  all: async () => (await http.get<{ tags: TagLookup[] }>('/api/v1/tags')).tags,
};

export const positionsApi = {
  forDepartment: async (departmentId: number) =>
    (await http.get<{ functions: PositionLookup[] }>(`/api/v1/positions?departmentId=${departmentId}`))
      .functions,
};

export const peopleApi = {
  /** `primaryLocality`: a department code whose people come first (0 = no preference). */
  search: async (value: string, maxResults = 10, primaryLocality = 0) =>
    (
      await http.get<{ people: PersonRef[] }>(
        `/api/v1/people/search?value=${encodeURIComponent(value)}&maxResults=${maxResults}&primaryLocality=${primaryLocality}`,
      )
    ).people,


  getDeputy: async (userGuid: string): Promise<PersonRef | null> => {
    const response = await fetch(
      `/api/v1/people/deputy?userGuid=${encodeURIComponent(userGuid)}`,
      { headers: { 'X-CSRF': '1' } },
    );
    if (response.status === 204) return null;
    if (!response.ok) throw new ApiError(response.status, await response.text());
    const data = (await response.json()) as { deputy: PersonRef };
    return data.deputy;
  },

  setDeputy: (request: SetDeputyRequest) => http.post<void>('/api/v1/people/deputy', request),
};
