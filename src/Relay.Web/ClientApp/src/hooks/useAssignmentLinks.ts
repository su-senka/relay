import { useMutation, useQuery, useQueryClient, type QueryClient } from '@tanstack/react-query';
import { assignmentsApi } from '../api/clients/assignments';
import type { AssignmentLink } from '../api/contracts';
import { ApiError } from '../api/http';

// "Related to".

export const linksKey = (id: number) => ['assignments', 'links', id] as const;

/** The task's links; `enabled: false` where only a count is known and nobody asked yet. */
export function useAssignmentLinks(id: number, enabled = true) {
  return useQuery({ queryKey: linksKey(id), queryFn: () => assignmentsApi.links(id), enabled, staleTime: 30_000 });
}

/** Words for a refused link change. A 400 is the server's own sentence ("These tasks are already related."). */
export function linkErrorMessage(e: unknown): string {
  if (e instanceof ApiError) {
    if (e.status === 400) return e.message;
    if (e.status === 403) return 'Only someone who may edit at least one of the two tasks can add or remove a link.';
    if (e.status === 404) return 'The task is no longer available.';
  }
  return 'The link could not be saved. Please try again.';
}

/**
 * The answer is the task's links as they are now. The other task, the lists' link marks and both
 * histories changed too, so they load again.
 */
function settle(queryClient: QueryClient, id: number, links: AssignmentLink[]) {
  queryClient.setQueryData(linksKey(id), links);
  void queryClient.invalidateQueries({
    queryKey: ['assignments'],
    predicate: (q) => q.queryKey[1] !== 'detail' && !(q.queryKey[1] === 'links' && q.queryKey[2] === id),
  });
  void queryClient.invalidateQueries({ queryKey: ['changes'] });
}

export function useLinkMutations(id: number) {
  const queryClient = useQueryClient();
  const add = useMutation({
    mutationFn: (targetId: number) => assignmentsApi.addLink(id, targetId),
    onSuccess: (links) => settle(queryClient, id, links),
  });
  const remove = useMutation({
    mutationFn: (linkId: number) => assignmentsApi.removeLink(id, linkId),
    onSuccess: (links) => settle(queryClient, id, links),
  });
  return { add, remove };
}
