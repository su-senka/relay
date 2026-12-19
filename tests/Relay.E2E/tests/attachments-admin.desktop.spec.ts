import { test, expect } from '@playwright/test';
import { createAssignment, uploadAttachment } from '../lib/api';
import { RUN, USERS, storageStatePath } from '../lib/env';

/**
 * Admin → Attachments: a department admin finds a file, downloads it and deletes it (the row
 * then reads "Deleted", with no download); a super-admin restores it from App → Attachments.
 */
const fileName = `admin-${RUN}.txt`;
let assignmentId = 0;

test.beforeAll(async () => {
  assignmentId = await createAssignment('departmentAdmin', { name: `Attachment admin ${RUN}`, solverGuids: [USERS.user.guid] });
  await uploadAttachment('departmentAdmin', assignmentId, fileName, `Obsah ${RUN}`);
});

test.describe.serial('attachments admin', () => {
  test('a department admin filters, downloads and deletes', async ({ browser }) => {
    const ctx = await browser.newContext({ storageState: storageStatePath('departmentAdmin'), acceptDownloads: true });
    const page = await ctx.newPage();
    await page.goto('/admin?s=attachments');
    await page.getByLabel('File name').fill(fileName);
    const row = page.getByText(fileName, { exact: true });
    await expect(row).toBeVisible();

    await page.getByRole('button', { name: `Actions for ${fileName}` }).click();
    const download = page.waitForEvent('download');
    await page.getByRole('menuitem', { name: 'Download' }).click();
    expect((await download).suggestedFilename()).toBe(fileName);

    await page.getByRole('button', { name: `Actions for ${fileName}` }).click();
    await page.getByRole('menuitem', { name: 'Delete' }).click();
    await page.getByRole('dialog').getByRole('button', { name: 'Delete' }).click();
    await expect(page.getByText('Attachment deleted.')).toBeVisible();

    await page.getByRole('radio', { name: 'Deleted' }).click();
    await expect(page.getByText('Deleted', { exact: true })).toBeVisible();
    await page.getByRole('button', { name: `Actions for ${fileName}` }).click();
    await expect(page.getByRole('menuitem', { name: 'Download' })).toHaveCount(0);
    await expect(page.getByRole('menuitem', { name: 'Restore' })).toHaveCount(0);
    await ctx.close();
  });

  test('a super-admin restores it', async ({ browser }) => {
    const ctx = await browser.newContext({ storageState: storageStatePath('superAdmin') });
    const page = await ctx.newPage();
    await page.goto('/admin?s=appAttachments');
    await page.getByRole('radio', { name: 'Deleted' }).click();
    await page.getByLabel('File name').fill(fileName);
    await page.getByRole('button', { name: `Actions for ${fileName}` }).click();
    await page.getByRole('menuitem', { name: 'Restore' }).click();
    await expect(page.getByText('Attachment restored.')).toBeVisible();
    await ctx.close();
  });
});
