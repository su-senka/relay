import { test, expect } from '@playwright/test';
import { createAssignment, detail } from '../lib/api';
import { RUN, USERS, storageStatePath } from '../lib/env';
import { expectNoMail, readable, waitForMail } from '../lib/mailpit';

/**
 * `@` mentions: mentioning someone not on the task in a comment adds them as
 * Informed in the same save. The author is told who, and the person gets one short "Mention",
 * not "Added to task" or the comment notice.
 */
test.describe('as the Solver', () => {
  test.use({ storageState: storageStatePath('user') });

  test('mentioning a colleague not on the task adds them as Informed with one Mention', async ({ page }) => {
    const id = await createAssignment('superAdmin', { name: `Mention ${RUN}`, solverGuids: [USERS.user.guid], informedGuids: [] });
    const code = (await detail('superAdmin', id)).code;

    await page.goto(`/assignments/${id}`);
    const editor = page.locator('.ProseMirror');
    await editor.click();
    await page.keyboard.type(`Please take a look @${USERS.user2.name}`);

    const list = page.getByRole('listbox', { name: 'People' });
    const option = list.getByRole('option', { name: new RegExp(USERS.user2.name) });
    await expect(option).toContainText('Will be added as Informed');
    // You can't mention yourself.
    await expect(list.getByRole('option', { name: new RegExp(USERS.user.name) })).toHaveCount(0);
    await page.keyboard.press('Enter');
    await expect(list).toBeHidden();

    await page.getByRole('button', { name: 'Add comment' }).click();

    await expect(page.getByText(`Added as Informed: ${USERS.user2.name}`)).toBeVisible();
    await expect.poll(async () => (await detail('superAdmin', id)).informed.map((p) => p.guid)).toContain(USERS.user2.guid);

    const mention = await waitForMail(`${code} - Mention`, USERS.user2.mail);
    const text = readable(mention);
    expect(text).toContain(`${USERS.user.name} mentioned you on task`);
    expect(text).toContain('and added you as Informed');
    expect(text).toContain('in a comment');

    await expectNoMail(`${code} - Added to task`, USERS.user2.mail);
    await expectNoMail(`${code} - New comment`, USERS.user2.mail);
  });
});
