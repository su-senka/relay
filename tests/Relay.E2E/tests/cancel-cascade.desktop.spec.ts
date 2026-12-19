import { test, expect } from '@playwright/test';
import { createAssignment, detail, editAssignment, patchStatus } from '../lib/api';
import { RUN, storageStatePath } from '../lib/env';

/**
 * Cancel / reopen: a cancel carries the open
 * sub-tasks along at any depth, the reopen brings exactly those back, and a cascaded sub-task can't
 * be reopened on its own nor take new sub-tasks.
 */
test.use({ storageState: storageStatePath('superAdmin') });

const CANCELED = 2;
const ONGOING = 0;

async function tree(label: string) {
  const root = await createAssignment('superAdmin', { name: `${label} ${RUN}` });
  const child = await createAssignment('superAdmin', { name: `${label} child ${RUN}`, parentId: root });
  const grandchild = await createAssignment('superAdmin', { name: `${label} vnuk ${RUN}`, parentId: child });
  return { root, child, grandchild };
}

test('the API cascades a cancel and restores it on reopen', async () => {
  const { root, child, grandchild } = await tree('Cascade');

  await editAssignment('superAdmin', root, { state: CANCELED });
  expect((await detail('superAdmin', grandchild)).state).toBe(CANCELED);

  // Neither a reopen of a cascaded sub-task nor a new sub-task under the canceled tree.
  expect((await patchStatus('superAdmin', child, { state: ONGOING })).status).toBe(422);
  await expect(createAssignment('superAdmin', { name: `New ${RUN}`, parentId: child })).rejects.toThrow(/422/);

  await editAssignment('superAdmin', root, { state: ONGOING });
  expect((await detail('superAdmin', child)).state).toBe(ONGOING);
  expect((await detail('superAdmin', grandchild)).state).toBe(ONGOING);
});

test('the inline State asks first, and the sub-task says why it is canceled', async ({ page }) => {
  const { root, grandchild } = await tree('Confirm');

  await page.goto(`/assignments/${root}`);
  await page.getByRole('button', { name: 'Edit: State' }).click();
  await page.getByRole('combobox', { name: 'State' }).click();
  await page.getByRole('option', { name: 'Canceled' }).click();
  await page.getByRole('button', { name: 'Save', exact: true }).click();

  const dialog = page.getByRole('dialog', { name: 'Cancel task' });
  await expect(dialog).toContainText('2 open sub-tasks are canceled too.');
  await dialog.getByRole('button', { name: 'Cancel task' }).click();
  await page.getByRole('dialog', { name: 'Change note' }).getByRole('button', { name: 'Save without note' }).click();
  await expect(page.getByRole('button', { name: 'Edit: State' })).toContainText('Canceled');

  await page.goto(`/assignments/${grandchild}`);
  await expect(page.getByText('Canceled with parent task').first()).toBeVisible();
  await expect(page.getByText(/Reopens with its parent task/)).toBeVisible();
  await expect(page.getByText('Canceled with parent task')).toBeVisible();
  await expect(page.getByRole('link', { name: 'Create sub-task' })).toHaveCount(0);
});
