import { test as setup, expect } from '@playwright/test';
import { USERS, storageStatePath, type Role } from '../lib/env';

/** Signs every role in once through the real Keycloak form; the suites reuse the cookies. */
for (const role of Object.keys(USERS) as Role[]) {
  setup(`sign in as ${role}`, async ({ page }) => {
    const u = USERS[role];
    await page.goto('/');
    await page.getByRole('button', { name: 'Sign in' }).click();
    await page.locator('#username').fill(u.login);
    await page.locator('#password').fill(u.password);
    await page.locator('#kc-login').click();
    await expect(page.getByRole('button', { name: 'Sign in' })).toHaveCount(0, { timeout: 30_000 });
    await page.context().storageState({ path: storageStatePath(role) });
  });
}
