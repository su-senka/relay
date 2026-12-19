import { expect, test } from '@playwright/test';
import { currentUser, signIn } from '../support/session';
import { users } from '../support/users';

test.describe('anonymous', () => {
  test('has no session', async ({ request }) => {
    expect(await currentUser(request)).toBeNull();
  });

  test('cannot reach the API through the proxy', async ({ request }) => {
    const response = await request.get('/api/v1/tags', { headers: { 'X-CSRF': '1' } });
    expect(response.status()).toBe(401);
  });
});

test.describe('member', () => {
  test.use({ storageState: users.member.storageState });

  test('is the seeded person and not an administrator', async ({ request }) => {
    const user = await currentUser(request);
    expect(user?.id).toBe(users.member.id);
    expect(user?.name).toBe(users.member.name);
    expect(user?.isSuperAdmin).toBe(false);
  });
});

test.describe('admin', () => {
  test.use({ storageState: users.admin.storageState });

  test('carries the administrator role from Keycloak', async ({ request }) => {
    const user = await currentUser(request);
    expect(user?.id).toBe(users.admin.id);
    expect(user?.isSuperAdmin).toBe(true);
  });
});

test('signing out ends the session', async ({ browser, baseURL }) => {
  // Its own sign-in: signing out ends the Keycloak session, and the saved member state must survive.
  const context = await browser.newContext({ baseURL, ignoreHTTPSErrors: true });
  const page = await context.newPage();
  await signIn(page, users.member, baseURL!);

  await page.goto('/bff/logout');

  await expect.poll(async () => currentUser(context.request)).toBeNull();
  await context.close();
});
