import { test, expect } from '@playwright/test';
import { api, createAssignment, detail, editAssignment } from '../lib/api';
import { RUN, USERS, storageStatePath } from '../lib/env';

/**
 * The shared editor: a link from the dialog, text typed
 * after it stays plain, a named colour; and the server's sanitizing of comments and Description.
 */
test.use({ storageState: storageStatePath('superAdmin') });

let id = 0;
test.beforeAll(async () => {
  id = await createAssignment('superAdmin', { name: `Formatting ${RUN}`, solverGuids: [USERS.user.guid] });
});

test('a comment with a link and a colour, through the toolbar', async ({ page }) => {
  await page.goto(`/assignments/${id}`);
  // The detail page has one editor: the new comment's.
  const editor = page.locator('.ProseMirror');
  const comments = page.locator('div').filter({ has: editor }).filter({ has: page.getByRole('button', { name: 'Add comment' }) }).last();

  await editor.click();
  await page.keyboard.type('Viz ');
  await comments.getByRole('button', { name: 'Odkaz' }).click();
  const dialog = page.getByRole('dialog', { name: 'Insert link' });
  await dialog.getByLabel('Address').fill('www.example.org');
  await dialog.getByLabel('Text').fill('the site');
  await dialog.getByRole('button', { name: 'Insert' }).click();
  // Focus is back in the text, not on the toolbar button (a space there reopened the dialog).
  await expect(dialog).toBeHidden();
  await expect(editor).toBeFocused();
  await page.keyboard.type(' and then careful');

  // Colour the last word.
  for (let i = 0; i < 'careful'.length; i++) await page.keyboard.press('Shift+ArrowLeft');
  await comments.getByRole('button', { name: 'Text color' }).click();
  await page.getByRole('menuitem', { name: 'Red' }).click();
  await expect(editor).toBeFocused();

  await comments.getByRole('button', { name: 'Add comment' }).click();
  // Posted: the editor is empty again, so what's below is the comment, not the draft.
  await expect(editor).toHaveText('');

  const link = page.getByRole('link', { name: 'the site' });
  await expect(link).toHaveAttribute('href', 'https://www.example.org');
  await expect(link).toHaveAttribute('target', '_blank');
  await expect(page.locator('[data-color="red"]', { hasText: 'careful' })).toBeVisible();

  // Stored as the server's policy writes it: the typed text is outside the link.
  const stored = await api<{ comments: { text: string }[] }>('superAdmin', 'GET', `/comments?assignmentId=${id}`);
  const text = stored.comments.map((c) => c.text).find((t) => t.includes('the site'))!;
  expect(text).toContain('>the site</a> and then ');
  expect(text).toContain('<span data-color="red">careful</span>');
});

test('the server strips unsafe links and styles from a comment and from Description', async () => {
  const dirty = '<p style="color:red" onclick="x()"><a href="javascript:alert(1)">a</a> <a href="https://ok.cz">b</a></p>';

  await api('superAdmin', 'POST', '/comments', { assignmentId: id, text: dirty, authorGuid: USERS.superAdmin.guid });
  const stored = await api<{ comments: { text: string }[] }>('superAdmin', 'GET', `/comments?assignmentId=${id}`);
  const comment = stored.comments.map((c) => c.text).find((t) => t.includes('ok.cz'))!;
  for (const bad of ['javascript:', 'style=', 'onclick']) expect(comment).not.toContain(bad);

  await editAssignment('superAdmin', id, { description: dirty });
  const description = (await detail('superAdmin', id)).description;
  for (const bad of ['javascript:', 'style=', 'onclick']) expect(description).not.toContain(bad);
  expect(description).toContain('href="https://ok.cz"');
});
