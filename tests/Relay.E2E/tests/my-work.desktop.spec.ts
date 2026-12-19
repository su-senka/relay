import { test, expect } from '@playwright/test';
import { api, createAssignment, detail, editAssignment } from '../lib/api';
import { RUN, USERS, YEAR, storageStatePath } from '../lib/env';

/**
 * My work: a regular user lands on it, an admin of the department on
 * Dashboard with My work in the left menu; the blocks show my work, what I opened and what
 * others did; a task locked away from me since is in none of them.
 */

test.describe('as a member of the department', () => {
  test.use({ storageState: storageStatePath('user') });

  test('lands on My work, which shows my work, what I opened and what others did', async ({ page }) => {
    // createAssignment makes `user` the Solver. The block shows the first ten by deadline and the
    // other specs give `user` plenty of work: due on 2 January, this one comes first.
    const mine = await createAssignment('superAdmin', {
      name: `My work ${RUN}`,
      dateStarted: `${YEAR}-01-01T00:00:00Z`,
      dateOfExpectedCompletion: `${YEAR}-01-02T00:00:00Z`,
    });

    await page.goto('/');
    await expect(page).toHaveURL(/\/my-work$/);
    await expect(page.getByRole('heading', { name: 'My work', level: 1 })).toBeVisible();
    await expect(page.getByRole('list', { name: 'My work in progress' }).getByRole('link', { name: `My work ${RUN}` })).toBeVisible();

    // The detail notes the view once the task has loaded; a full page load would cut that request off.
    const viewed = page.waitForResponse((r) => r.url().endsWith(`/assignments/${mine}/viewed`));
    await page.getByRole('link', { name: `My work ${RUN}` }).first().click();
    await viewed;
    await editAssignment('superAdmin', mine, { name: `My work ${RUN} renamed` });

    await page.goto('/my-work');
    await expect(page.getByRole('list', { name: 'Viewed' }).getByRole('link', { name: `My work ${RUN} renamed` })).toBeVisible();
    const activity = page.getByRole('list', { name: 'Activity' }).getByRole('listitem')
      .filter({ has: page.getByRole('link', { name: `My work ${RUN} renamed` }) });
    await expect(activity.first()).toContainText(USERS.superAdmin.name);
  });

  test('a task locked away from me since I opened it is in no block', async ({ page }) => {
    const other = await createAssignment('superAdmin', { name: `Someone else's locked ${RUN}`, solverGuids: [USERS.user2.guid] });
    const viewed = page.waitForResponse((r) => r.url().endsWith(`/assignments/${other}/viewed`));
    await page.goto(`/assignments/${other}`);
    await viewed;
    await page.goto('/my-work');
    await expect(page.getByRole('list', { name: 'Viewed' }).getByRole('link', { name: `Someone else's locked ${RUN}` })).toBeVisible();

    await api('superAdmin', 'POST', `/assignments/${other}/lock`, { rowVersion: (await detail('superAdmin', other)).rowVersion });

    await page.reload();
    await expect(page.getByRole('heading', { name: 'My work', level: 1 })).toBeVisible();
    await expect(page.getByText(`Someone else's locked ${RUN}`)).toHaveCount(0);
  });
});

test.describe('as an admin of the department', () => {
  test.use({ storageState: storageStatePath('departmentAdmin') });

  test('lands on Dashboard and reaches My work from the left menu, not the account menu', async ({ page }) => {
    await page.goto('/');
    await expect(page).toHaveURL(/\/dashboard$/);
    await page.getByRole('button', { name: /^Account/ }).click();
    await expect(page.getByRole('menuitem', { name: 'Sign out' })).toBeVisible();
    await expect(page.getByRole('menuitem', { name: 'My work' })).toHaveCount(0);
    await page.keyboard.press('Escape');
    await page.getByRole('navigation', { name: 'Main navigation' }).getByRole('link', { name: 'My work' }).click();
    await expect(page).toHaveURL(/\/my-work$/);
    await expect(page.getByRole('heading', { name: 'My work', level: 1 })).toBeVisible();
  });
});
