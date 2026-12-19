import { test, expect } from '@playwright/test';
import { api, createAssignment, detail, editAssignment } from '../lib/api';
import { NEXT, RUN, YEAR, storageStatePath } from '../lib/env';

/**
 * History and the report: what happens to a sub-task shows
 * on the parent with code and name, without the "System changes" switch, and the report prints
 * every change with its details, the automatic % left out.
 */
test.use({ storageState: storageStatePath('superAdmin') });

let parentId = 0;
let canceledCode = '';
const canceledName = `Podklady ${RUN}`;
const deletedName = `Koncept ${RUN}`;

test.beforeAll(async () => {
  parentId = await createAssignment('superAdmin', { name: `History ${RUN}`, description: '<p>First text</p>' });
  const canceled = await createAssignment('superAdmin', { name: canceledName, parentId });
  const deleted = await createAssignment('superAdmin', { name: deletedName, parentId });
  canceledCode = (await detail('superAdmin', canceled)).code;

  await editAssignment('superAdmin', canceled, { state: 2 });
  await editAssignment('superAdmin', canceled, { state: 0 });
  await api('superAdmin', 'DELETE', `/assignments/${deleted}`);
  await editAssignment('superAdmin', parentId, { description: '<p>Second text</p>', dateOfExpectedCompletion: `${NEXT}-01-15T00:00:00Z` });
});

test('the parent’s History shows its sub-tasks without the system switch', async ({ page }) => {
  await page.goto(`/assignments/${parentId}`);
  // The History card: the one that holds the "System changes" switch.
  const history = page.locator('div').filter({ has: page.getByRole('switch', { name: /System changes/ }) }).filter({ hasText: 'Sub-task deleted' }).last();

  await expect(history.getByText('Sub-task canceled')).toBeVisible();
  await expect(history.getByText('Sub-task reopened')).toBeVisible();
  await expect(history.getByText('Sub-task deleted')).toBeVisible();
  await expect(history.getByText(canceledName).first()).toBeVisible();
  await expect(page.getByRole('switch', { name: /System changes/ })).not.toBeChecked();
});

test('the report prints every change with its details', async ({ page }) => {
  await page.goto(`/assignments/${parentId}/report`);

  await expect(page.getByText('Old description')).toBeVisible();
  await expect(page.getByText('First text')).toBeVisible();
  await expect(page.getByText('Second text').first()).toBeVisible();
  await expect(page.getByText(`31. 12. ${YEAR} → 15. 1. ${NEXT}`)).toBeVisible();
  await expect(page.getByText('Sub-task canceled')).toBeVisible();
  await expect(page.getByText('Sub-task reopened')).toBeVisible();
  await expect(page.getByText('Sub-task deleted')).toBeVisible();
  // Code and name together, so two sub-tasks of the same name stay apart.
  await expect(page.getByText(`${canceledCode} ${canceledName}`).first()).toBeVisible();
  // The parent's automatic % after the sub-task changes is not a line of its own.
  await expect(page.getByText('Progress changed')).toHaveCount(0);
});
