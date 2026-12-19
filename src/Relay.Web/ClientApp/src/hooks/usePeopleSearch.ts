import { useQuery, type UseQueryResult } from '@tanstack/react-query';
import { peopleApi } from '../api/clients/lookups';
import { ApiError } from '../api/http';
import { useChosenDepartment } from '../context/department';

/**
 * Person search for the pickers: people of the department chosen in the header come first, then the
 * rest (the server matches the department code in the AD name). A query under two characters asks nothing.
 */
export function usePeopleSearch(query: string) {
  const { data: department } = useChosenDepartment();
  const departmentCode = department?.code ?? 0;
  return useQuery({
    queryKey: ['people', 'search', query, departmentCode],
    queryFn: () => peopleApi.search(query, 10, departmentCode),
    enabled: query.trim().length >= 2,
    staleTime: 60_000,
  });
}

/**
 * What a picker says when it offers nobody. Searching is limited per person and minute (the API
 * answers 429): then nobody was looked for, so it must not read as "nobody found".
 */
export function peopleSearchEmptyText(query: string, search: UseQueryResult<unknown>): string {
  if (search.error instanceof ApiError && search.error.status === 429) return 'Too many searches in a short time. Try again in a moment.';
  return query.trim().length < 2 ? 'Type at least 2 characters' : 'Nobody found';
}
