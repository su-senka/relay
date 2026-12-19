import { useQuery } from '@tanstack/react-query';
import { http, ApiError, UNAUTHORIZED } from '../api/http';
import { clearAllDrafts } from '../hooks/useCommentDraft';
import type { UserInfo } from './types';

export const userQueryKey = ['bff', 'user'] as const;

async function fetchUser(): Promise<UserInfo | null> {
  try {
    return await http.get<UserInfo>('/bff/user');
  } catch (error) {
    if (error instanceof ApiError && error.status === UNAUTHORIZED) {
      return null;
    }
    throw error;
  }
}


export function useUser() {
  return useQuery({
    queryKey: userQueryKey,
    queryFn: fetchUser,
    staleTime: 60_000,
    retry: false,
  });
}


export function login(returnUrl?: string) {
  const target = returnUrl ?? window.location.pathname + window.location.search;
  window.location.assign(`/bff/login?returnUrl=${encodeURIComponent(target)}`);
}


export function logout() {
  // Unsent comments stay on this device only until the person leaves.
  clearAllDrafts();
  window.location.assign('/bff/logout');
}
