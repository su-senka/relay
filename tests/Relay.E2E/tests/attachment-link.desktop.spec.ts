import { test, expect } from '@playwright/test';
import { createAssignment, uploadAttachment } from '../lib/api';
import { RUN, USERS, storageStatePath } from '../lib/env';

/**
 * "Copy read-only link": the copied link is the
 * in-app viewer. It signs a person in first, then opens for someone who can read the task and
 * shows the no-access page to anyone else. Never a public link.
 */
const fileName = `odkaz-${RUN}.txt`;
let assignmentId = 0;
let attachmentId = 0;

test.beforeAll(async () => {
  assignmentId = await createAssignment('superAdmin', { name: `Attachment link ${RUN}`, solverGuids: [USERS.user.guid] });
  attachmentId = await uploadAttachment('superAdmin', assignmentId, fileName, `Attachment text ${RUN}`);
});

test.describe('a reader', () => {
  test.use({ storageState: storageStatePath('superAdmin') });

  test('copies the viewer link from the detail page', async ({ page, context }) => {
    await context.grantPermissions(['clipboard-read', 'clipboard-write']);
    await page.goto(`/assignments/${assignmentId}`);
    await page.getByRole('button', { name: 'Copy read-only link' }).click();
    await expect(page.getByText('Link copied.')).toBeVisible();
    const copied = await page.evaluate(() => navigator.clipboard.readText());
    expect(copied).toBe(new URL(`/attachments/${attachmentId}/view`, page.url()).href);
  });
});

test.describe('opening the link', () => {
  test.use({ storageState: { cookies: [], origins: [] } });

  test('signed out: sign in first, then the file opens', async ({ page }) => {
    const u = USERS.user;
    await page.goto(`/attachments/${attachmentId}/view`);
    await page.getByRole('button', { name: 'Sign in' }).click();
    await page.locator('#username').fill(u.login);
    await page.locator('#password').fill(u.password);
    await page.locator('#kc-login').click();
    await expect(page).toHaveURL(new RegExp(`/attachments/${attachmentId}/view$`), { timeout: 30_000 });
    await expect(page.getByText(`Attachment text ${RUN}`)).toBeVisible();
  });
});

test.describe('someone who cannot read the task', () => {
  test.use({ storageState: storageStatePath('otherDepartment') });

  test('gets the no-access page, not the file', async ({ page }) => {
    await page.goto(`/attachments/${attachmentId}/view`);
    await expect(page.getByText("You don't have access to the attachment")).toBeVisible();
    await expect(page.getByText(`Attachment text ${RUN}`)).toHaveCount(0);
  });
});
