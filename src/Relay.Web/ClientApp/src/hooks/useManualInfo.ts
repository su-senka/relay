import { useQuery } from '@tanstack/react-query';
import { manualApi, manualQueryKey } from '../api/clients/manual';

/** Whether there is a manual (Manual); the side navigation and Admin share this one cache entry. */
export function useManualInfo() {
  return useQuery({ queryKey: manualQueryKey, queryFn: manualApi.info, staleTime: 5 * 60_000 });
}
