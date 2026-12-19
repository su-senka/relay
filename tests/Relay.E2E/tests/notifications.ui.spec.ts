import { test, expect } from '@playwright/test';
import { api, createAssignment, detail, editAssignment } from '../lib/api';
import { RUN, USERS } from '../lib/env';

test('notification switches on an assignment save at once and survive a reload', async ({ page }, info) => {
  const id = await createAssignment('superAdmin', { name: `Switches UI ${RUN} ${info.project.name}`, solverGuids: [USERS.user.guid] });

  await page.goto(`/assignments/${id}`);
  await page.getByRole('button', { name: /Task notifications/ }).click();
  const dialog = page.getByRole('dialog', { name: 'Notifications', exact: true });
  for (const label of ['Task changes', 'Comments', 'Attachments']) {
    const sw = dialog.getByRole('switch', { name: label }).or(dialog.getByRole('checkbox', { name: label }));
    await expect(sw).toBeChecked();
    await sw.click();
    await expect(sw).not.toBeChecked();
  }
  await expect.poll(async () => (await api<{ settings: number }>('user', 'GET', `/notification-settings/${id}`)).settings).toBe(0);

  await page.reload();
  await page.getByRole('button', { name: 'Task notifications (off)' }).click();
  for (const label of ['Task changes', 'Comments', 'Attachments'])
    await expect(page.getByRole('dialog', { name: 'Notifications', exact: true })
      .getByRole('switch', { name: label }).or(page.getByRole('checkbox', { name: label }))).not.toBeChecked();
});

test('a change by someone else shows in the bell and opens the assignment', async ({ page }, info) => {
  const name = `Zvonek ${RUN} ${info.project.name}`;
  const id = await createAssignment('superAdmin', { name, solverGuids: [USERS.user.guid] });
  await editAssignment('superAdmin', id, { percentFinished: 15 });
  const { code } = await detail('superAdmin', id);

  await page.goto('/');
  const bell = page.getByRole('button', { name: /^Notifications/ });
  // The row says what happened, names the task and gives its number (not the mail's subject).
  const row = page.getByRole('dialog', { name: 'Notifications', exact: true }).getByRole('link').filter({ hasText: name });
  // The outbox runs every ten seconds; the bell polls.
  await expect(async () => {
    await page.reload();
    await bell.click();
    await expect(row.first()).toBeVisible({ timeout: 3_000 });
  }).toPass({ timeout: 60_000 });
  await expect(row.first()).toContainText('Task changed');
  await expect(row.first()).toContainText(code);
  await expect(row.first()).not.toContainText('TT20');
  await row.first().click();
  await expect(page.getByRole('heading', { name })).toBeVisible();
});
