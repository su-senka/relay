import { test, expect, type Page } from '@playwright/test';
import { api, apiStatus, createAssignment, detail } from '../lib/api';
import { RUN, USERS, storageStatePath } from '../lib/env';
import { expectNoMail, waitForMail } from '../lib/mailpit';

/**
 * Mail mode and allow-list are app-wide: this file runs in its own project after every other one,
 * so it never starves the mail checks elsewhere, and puts the original setting back at the end.
 */
test.use({ storageState: storageStatePath('superAdmin') });
test.describe.configure({ mode: 'serial' });

type Settings = { mode: 'Off' | 'AllowList' | 'On'; allowList: string[] };
let original: Settings;

async function upload(page: Page, content: string) {
  await page.getByLabel('JSON file with the list').setInputFiles({
    name: 'allow-list.json', mimeType: 'application/json', buffer: Buffer.from(content),
  });
}

async function commentOnFreshTask(label: string) {
  const id = await createAssignment('superAdmin', {
    name: `${label} ${RUN}`, solverGuids: [USERS.user.guid], coworkersGuids: [USERS.user2.guid],
  });
  await api('superAdmin', 'POST', '/comments', { assignmentId: id, text: label, authorGuid: USERS.superAdmin.guid });
  return `${(await detail('superAdmin', id)).code} - New comment`;
}

test.beforeAll(async () => {
  original = await api<Settings>('superAdmin', 'GET', '/email-settings');
});

test.afterAll(async () => {
  await api('superAdmin', 'PUT', '/email-settings/mode', { mode: original.mode });
});

test('only a super-admin may change the mail mode', async () => {
  expect([401, 403]).toContain((await apiStatus('departmentAdmin', 'PUT', '/email-settings/mode', { mode: 'Off' })).status);
});

test('an invalid allow-list is refused with the reason in Czech', async ({ page }) => {
  await page.goto('/admin?s=email');
  await upload(page, '["user01@example.com", "not an address"]');
  await expect(page.getByText(/is neither an email address nor a domain/)).toBeVisible();
  await upload(page, '{ nope');
  await expect(page.getByText(/The file isn't valid JSON/)).toBeVisible();
});

test('allow-list with one address: only that person gets mail', async ({ page }) => {
  await page.goto('/admin?s=email');
  await upload(page, JSON.stringify([USERS.user.mail, '@elsewhere.example']));
  await expect(page.getByText('Allow list uploaded (2).')).toBeVisible();
  await page.getByRole('group', { name: 'Email mode' }).getByRole('button', { name: 'Allow list', exact: true }).click();
  await expect(page.getByText('Email mode changed.')).toBeVisible();

  const subject = await commentOnFreshTask('Seznam adres');
  await waitForMail(subject, USERS.user.mail);
  await expectNoMail(subject, USERS.user2.mail, 15_000);
});

test('allow-list with a domain: everyone in it gets mail', async ({ page }) => {
  await page.goto('/admin?s=email');
  await upload(page, '{ "allowList": ["@example.com"] }');
  await expect(page.getByText('Allow list uploaded (1).')).toBeVisible();

  const subject = await commentOnFreshTask('Domain list');
  await waitForMail(subject, USERS.user.mail);
  await waitForMail(subject, USERS.user2.mail);
});

test('mode off: no mail at all, but the in-app notice still arrives', async ({ page }) => {
  await page.goto('/admin?s=email');
  await page.getByRole('group', { name: 'Email mode' }).getByRole('button', { name: 'Off', exact: true }).click();
  await expect(page.getByText('Email mode changed.')).toBeVisible();

  const subject = await commentOnFreshTask('Off');
  await expectNoMail(subject, USERS.user.mail, 20_000);
  const inbox = await api<{ items: { message: string }[] }>('user', 'GET', '/notifications');
  expect(inbox.items.some((i) => i.message.includes(subject))).toBe(true);
});

test('mode on: everyone again', async ({ page }) => {
  await page.goto('/admin?s=email');
  await page.getByRole('group', { name: 'Email mode' }).getByRole('button', { name: 'On', exact: true }).click();
  await expect(page.getByText('Email mode changed.')).toBeVisible();
  const subject = await commentOnFreshTask('On');
  await waitForMail(subject, USERS.user2.mail);
});
