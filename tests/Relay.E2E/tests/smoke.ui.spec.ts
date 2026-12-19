import { test, expect } from '@playwright/test';
import { createAssignment } from '../lib/api';
import { RUN } from '../lib/env';

test('signed-in user opens an assignment detail', async ({ page }, info) => {
  const name = `Smoke ${RUN} ${info.project.name}`;
  const id = await createAssignment('superAdmin', { name });

  await page.goto(`/assignments/${id}`);
  await expect(page.getByRole('heading', { name })).toBeVisible();
});
