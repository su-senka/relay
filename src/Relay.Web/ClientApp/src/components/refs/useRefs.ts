import { createContext, useContext } from 'react';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { refsApi } from '../../api/clients/refs';
import type { AssignmentRef } from '../../api/contracts';

/** id → what its `#` chip shows; undefined while it loads. */
export type RefMap = ReadonlyMap<number, AssignmentRef> | undefined;

/**
 * The chips of one text, resolved in one call. `RichHtml` provides it;
 * a chip outside one (in the editor) resolves itself.
 */
export const RefsContext = createContext<{ refs: RefMap } | null>(null);

export const useRefsContext = () => useContext(RefsContext);

export function useRefs(assignmentIds: readonly number[]): RefMap {
  const ids = [...new Set(assignmentIds)].sort((a, b) => a - b);
  const { data } = useQuery({
    queryKey: ['refs', ids],
    queryFn: () => refsApi.resolve({ assignmentIds: ids }),
    enabled: ids.length > 0,
    staleTime: 60_000,
    // A chip added to the editor changes the key: the others keep their data meanwhile instead of blinking.
    placeholderData: keepPreviousData,
    select: (r) => new Map(r.assignments.map((a) => [a.id, a])),
  });
  return data;
}

/** The assignment ids referenced in sanitized HTML. */
export function assignmentRefIds(html: string): number[] {
  if (!html.includes('data-ref')) return [];
  const doc = new DOMParser().parseFromString(html, 'text/html');
  return [...doc.querySelectorAll('span[data-ref="assignment"][data-id]')].map((el) => Number(el.getAttribute('data-id')));
}
