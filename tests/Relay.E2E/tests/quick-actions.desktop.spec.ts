import { test, expect } from '@playwright/test';
import { createAssignment } from '../lib/api';
import { RUN, storageStatePath } from '../lib/env';

/**
 * Tasks: quick actions. The ⋯ menu offers Hierarchie and
 * a new sub-task; the quick view has the same two next to Pin, and "Detail" opens the page.
 */
test.use({ storageState: storageStatePath('superAdmin') });

const name = `Quick actions ${RUN}`;
let id = 0;

test.beforeAll(async () => {
  id = await createAssignment('superAdmin', { name });
});

test('the row menu leads to a new sub-task and to the hierarchy', async ({ page }) => {
  await page.goto(`/assignments?q=${encodeURIComponent(name)}`);
  await page.getByRole('link', { name }).click({ button: 'right' });
  await page.getByRole('menuitem', { name: 'Create sub-task' }).click();
  await expect(page).toHaveURL(new RegExp(`/assignments/new\\?parentId=${id}$`));
  await expect(page.getByRole('heading', { name: 'Create sub-task' })).toBeVisible();

  await page.goBack();
  await page.getByRole('link', { name }).click({ button: 'right' });
  await page.getByRole('menuitem', { name: 'Show hierarchy' }).click();
  await expect(page).toHaveURL(new RegExp(`/assignments/${id}/hierarchy$`));
});

test('the quick view offers Detail, Hierarchie and a new sub-task', async ({ page }) => {
  await page.goto(`/assignments?q=${encodeURIComponent(name)}`);
  await page.getByRole('link', { name }).click();
  const panel = page.getByRole('region', { name: 'Task preview' });
  await expect(panel.getByRole('heading', { name })).toBeVisible();

  await expect(panel.getByRole('link', { name: 'Task hierarchy' })).toHaveAttribute('href', `/assignments/${id}/hierarchy`);
  await expect(panel.getByRole('link', { name: 'Create sub-task' })).toHaveAttribute('href', `/assignments/new?parentId=${id}`);
  await panel.getByRole('link', { name: 'Detail' }).click();
  await expect(page).toHaveURL(new RegExp(`/assignments/${id}$`));
});
