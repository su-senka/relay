import { expect, test } from '@playwright/test';
import { apiHeaders } from '../support/session';
import { users } from '../support/users';

test.use({ storageState: users.member.storageState });

test('rejects API calls without the CSRF header', async ({ request }) => {
  const response = await request.get('/api/v1/tags');
  expect(response.status()).toBe(400);
});

test('resolves the member to the department assigned in the app', async ({ request }) => {
  const response = await request.get(`/api/v1/departments/users/${users.member.id}/department`, {
    headers: apiHeaders,
  });
  expect(response.ok()).toBeTruthy();
  const department = await response.json();
  expect(department.code).toBe(users.member.departmentCode);
});

test('serves the member\'s assignment counts', async ({ request }) => {
  const response = await request.get('/api/v1/assignments/personal-counts', { headers: apiHeaders });
  expect(response.ok()).toBeTruthy();
});
