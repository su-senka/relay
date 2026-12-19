import { expect, type APIRequestContext, type Page } from '@playwright/test';
import { password, type DemoUser } from './users';

export interface BffUser {
  name: string | null;
  id: string | null;
  isSuperAdmin: boolean;
  roles: string[];
}

// Signs in through the real OIDC round trip: BFF -> Keycloak login form -> BFF callback.
export async function signIn(page: Page, user: DemoUser, baseURL: string): Promise<void> {
  const appOrigin = new URL(baseURL).origin;
  await page.goto('/bff/login?returnUrl=/');

  // Keycloak's login form ids are stable across themes and versions.
  await page.locator('#username').fill(user.username);
  await page.locator('#password').fill(password);
  await page.locator('#kc-login').click();

  // Back on the app, past the OIDC callback.
  await page.waitForURL((url) => url.origin === appOrigin && !url.pathname.startsWith('/signin-oidc'));
  await expect.poll(async () => (await currentUser(page.request))?.id).toBe(user.id);
}

export async function currentUser(request: APIRequestContext): Promise<BffUser | null> {
  const response = await request.get('/bff/user');
  if (response.status() === 401) return null;
  expect(response.ok()).toBeTruthy();
  return (await response.json()) as BffUser;
}

// The BFF rejects /api calls without this header; it is what stops cross-site form posts.
export const apiHeaders = { 'X-CSRF': '1' } as const;
