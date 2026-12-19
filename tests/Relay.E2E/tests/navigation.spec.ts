import { expect, test, type Page } from '@playwright/test';
import { users } from '../support/users';

// Fails the test on any uncaught error in the page, which a blank screen would otherwise hide.
function trackPageErrors(page: Page): Error[] {
  const errors: Error[] = [];
  page.on('pageerror', (error) => errors.push(error));
  return errors;
}

const memberRoutes = ['/', '/assignments', '/personal', '/profile'];

test.describe('member', () => {
  test.use({ storageState: users.member.storageState });

  for (const route of memberRoutes) {
    test(`renders ${route}`, async ({ page }) => {
      const errors = trackPageErrors(page);
      await page.goto(route);
      await expect(page.getByRole('main')).toBeVisible();
      await expect(page).toHaveURL(new RegExp(`${route === '/' ? '/$' : route}`));
      expect(errors).toEqual([]);
    });
  }

  test('is turned away from the admin console', async ({ page }) => {
    await page.goto('/admin');
    await expect(page).toHaveURL(/\/access-denied$/);
  });

  test('gets the not-found page for unknown routes', async ({ page }) => {
    const errors = trackPageErrors(page);
    await page.goto('/no-such-page');
    await expect(page).toHaveURL(/\/no-such-page$/);
    expect(errors).toEqual([]);
  });
});

test.describe('admin', () => {
  test.use({ storageState: users.admin.storageState });

  test('opens the admin console', async ({ page }) => {
    const errors = trackPageErrors(page);
    await page.goto('/admin');
    await expect(page).toHaveURL(/\/admin$/);
    await expect(page.getByRole('main')).toBeVisible();
    expect(errors).toEqual([]);
  });
});
