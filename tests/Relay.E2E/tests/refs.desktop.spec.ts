import { test, expect } from '@playwright/test';
import { api, createAssignment, detail } from '../lib/api';
import { RUN, USERS, storageStatePath } from '../lib/env';

/**
 * `#` references: typing `#` and part of a title in a comment offers the
 * department's tasks; the picked one is a chip drawn from live data with a preview; a reader who may not open
 * the referenced task sees only "#? · no access".
 */

test.describe('as a member of the department', () => {
  test.use({ storageState: storageStatePath('user') });

  test('# in a comment inserts a chip with the task’s title and a preview', async ({ page }) => {
    const first = await createAssignment('superAdmin', { name: `Referring ${RUN}`, solverGuids: [USERS.user.guid] });
    await createAssignment('superAdmin', { name: `Referenced ${RUN}`, solverGuids: [USERS.user.guid] });

    await page.goto(`/assignments/${first}`);
    const editor = page.locator('.ProseMirror');
    await editor.click();
    await page.keyboard.type(`See #Referenced ${RUN}`);

    const list = page.getByRole('listbox', { name: 'Tasks' });
    await expect(list.getByRole('option', { name: new RegExp(`Referenced ${RUN}`) })).toBeVisible();
    // The task being written in is never offered.
    await expect(list.getByRole('option', { name: new RegExp(`Referring ${RUN}`) })).toHaveCount(0);
    await page.keyboard.press('Enter');
    await expect(list).toBeHidden();

    await page.getByRole('button', { name: 'Add comment' }).click();

    const chip = page.getByRole('link', { name: new RegExp(`Referenced ${RUN}`) }).first();
    await expect(chip).toBeVisible();
    await chip.hover();
    await expect(page.getByRole('link', { name: 'Open' })).toBeVisible();
  });

  test('a referenced task the reader may not open is a stub', async ({ page }) => {
    const open = await createAssignment('superAdmin', { name: `Public ${RUN}`, solverGuids: [USERS.user.guid] });
    const secret = await createAssignment('superAdmin', { name: `Secret ref ${RUN}`, solverGuids: [USERS.user2.guid] });
    await api('superAdmin', 'POST', '/comments', {
      assignmentId: open,
      text: `<p>Viz <span data-ref="assignment" data-id="${secret}">#x</span></p>`,
      authorGuid: USERS.superAdmin.guid,
    });
    await api('superAdmin', 'POST', `/assignments/${secret}/lock`, { rowVersion: (await detail('superAdmin', secret)).rowVersion });

    await page.goto(`/assignments/${open}`);
    await expect(page.getByText('#? · no access')).toBeVisible();
    await expect(page.getByText(`Secret ref ${RUN}`)).toHaveCount(0);

    const resolved = await api<{ assignments: { id: number; visible: boolean; name?: string }[] }>(
      'user', 'POST', '/refs/resolve', { assignmentIds: [secret] },
    );
    expect(resolved.assignments).toEqual([{ id: secret, visible: false }]);
  });
});
