import { test, expect } from '@playwright/test';
import { api, createAssignment, detail } from '../lib/api';
import { RUN, USERS, storageStatePath } from '../lib/env';

/**
 * Cards that hold a list end inside the window and scroll their rows themselves; the overdue
 * card on the dashboard shows its rows (it once showed only the number, the list 0px tall); and
 * the list's columns give way to the card's width, so none of them hides off its right edge;
 * beside the docked inspector the list's card is as tall as its rows, and a row that spans the
 * table (an ancestor the reader may not open) adds no empty columns of its own.
 */
test.describe('as an admin of the department', () => {
  test.use({ storageState: storageStatePath('departmentAdmin') });

  test('Needs attention shows the overdue tasks under the number', async ({ page }) => {
    await page.setViewportSize({ width: 1440, height: 900 });
    await page.goto('/dashboard');
    const card = page.locator('.MuiPaper-root').filter({ has: page.getByRole('heading', { name: 'Needs attention' }) });
    const list = card.getByRole('list', { name: 'Overdue tasks' });
    // The seed has overdue tasks in the admin's department; without them the card says all is clear.
    await expect(list.getByRole('link').first()).toBeVisible();
    expect(await list.evaluate((el) => el.getBoundingClientRect().height)).toBeGreaterThan(150);
  });
});

test.describe('as a user', () => {
  test.use({ storageState: storageStatePath('user') });

  test('Notifications on the profile ends inside the window', async ({ page }) => {
    await page.setViewportSize({ width: 1280, height: 800 });
    await page.goto('/profile');
    const card = page.locator('.MuiPaper-root').filter({ has: page.getByRole('heading', { name: 'Notifications' }) });
    await expect(card).toBeVisible();
    await expect.poll(() => card.evaluate((el) => Math.round(el.getBoundingClientRect().bottom))).toBeLessThanOrEqual(800);
  });

  test('beside the sidebar the list keeps every shown column inside its card', async ({ page }) => {
    // An iPad held sideways: the sidebar is permanent and the card about 880px wide.
    await page.setViewportSize({ width: 1194, height: 834 });
    await page.goto('/assignments');
    const box = page.locator('[data-table-scroll]').first();
    await expect(box.locator('tbody tr[data-row-id]').first()).toBeVisible();
    expect(await box.evaluate((el) => el.scrollWidth - el.clientWidth)).toBeLessThanOrEqual(1);
    await expect(box.getByRole('columnheader', { name: 'Deadline' })).toBeVisible();
  });
});

test.describe('as a user, with the inspector docked', () => {
  test.use({ storageState: storageStatePath('user') });

  const dock = async (page: import('@playwright/test').Page) => {
    await page.setViewportSize({ width: 1920, height: 1080 });
    await page.goto('/assignments');
    await page.evaluate(() => localStorage.setItem('relay.inspector.docked', '1'));
  };

  test('a few rows make a short card, however tall the inspector', async ({ page }) => {
    const name = `Short list ${RUN}`;
    await createAssignment('superAdmin', { name });
    await dock(page);
    await page.goto(`/assignments?q=${encodeURIComponent(name)}`);
    const box = page.locator('[data-table-scroll]').first();
    await box.locator('tbody tr[data-row-id]').first().click();
    await expect(page.getByRole('heading', { name })).toBeVisible();
    const card = page.locator('.MuiPaper-root').filter({ has: box });
    const [cardHeight, boxHeight] = await Promise.all([card, box].map((l) => l.evaluate((el) => el.getBoundingClientRect().height)));
    expect(cardHeight - boxHeight).toBeLessThanOrEqual(4);
  });

  test('an ancestor the reader may not open adds no empty columns', async ({ page }) => {
    const parent = await createAssignment('superAdmin', { name: `Locked parent ${RUN}`, solverGuids: [USERS.user2.guid] });
    const child = `Visible child ${RUN}`;
    await createAssignment('superAdmin', { name: child, parentId: parent, solverGuids: [USERS.user.guid] });
    await api('superAdmin', 'POST', `/assignments/${parent}/lock`, { rowVersion: (await detail('superAdmin', parent)).rowVersion });

    await dock(page);
    await page.goto(`/assignments?q=${encodeURIComponent(child)}`);
    const box = page.locator('[data-table-scroll]').first();
    await expect(box.getByText("Task you don't have access to")).toBeVisible();
    // Every row fills exactly the columns the header shows, so the table has no others.
    const spans = await box.evaluate((el) => {
      const shown = (row: HTMLTableRowElement) =>
        [...row.cells].filter((c) => getComputedStyle(c).display !== 'none').reduce((sum, c) => sum + c.colSpan, 0);
      const table = el.querySelector('table')!;
      return [...table.rows].map(shown);
    });
    expect(new Set(spans).size).toBe(1);
  });
});
