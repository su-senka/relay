import { ApiError } from '../../api/http';

/** A secondary action: the quiet pill used across the app. */
export const quiet = { bgcolor: 'action.hover', color: 'text.primary', px: 1.75, '&:hover': { bgcolor: 'action.selected' } } as const;

/** The server's own words for a 4xx (they are written for people), our fallback otherwise. */
export function errorText(error: unknown, fallback = 'Something went wrong. Please try again.'): string {
  return error instanceof ApiError && error.status < 500 && error.message && error.message.length < 200 ? error.message : fallback;
}
