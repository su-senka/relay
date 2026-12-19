import { test, expect } from '@playwright/test';
import { createAssignment, detail } from '../lib/api';
import { RUN, USERS, storageStatePath } from '../lib/env';
import { fieldMessage, personOptions, pickSection, pickPerson, selectCategory, setDate, submitButton } from '../lib/form';

const today = new Date().toISOString().slice(0, 10);
const inDays = (n: number) => new Date(Date.now() + n * 86_400_000).toISOString().slice(0, 10);

test.describe('create form', () => {
  // A top-level task is for app admins and the department's admins and position holders.
  test.use({ storageState: storageStatePath('departmentAdmin') });

  test('empty form names every missing field and stays on the page', async ({ page }) => {
    await page.goto('/assignments/new');
    // A new top-level task is due at the end of its year; cleared, it is required.
    const due = page.getByLabel('Deadline');
    await expect(due).toHaveValue(`${new Date().getFullYear()}-12-31`);
    await due.fill('');
    await submitButton(page, 'Create task').click();

    await expect(fieldMessage(page, 'Fill in the task name.')).toBeVisible();
    await expect(fieldMessage(page, 'Fill in the deadline.')).toBeVisible();
    await expect(fieldMessage(page, 'Pick a solver.')).toBeVisible();
    await expect(fieldMessage(page, 'Pick at least one section.')).toBeVisible();
    await expect(page).toHaveURL(/\/assignments\/new$/);
  });

  test('due date before start is refused', async ({ page }) => {
    await page.goto('/assignments/new');
    await setDate(page, 'Start', inDays(5));
    await setDate(page, 'Deadline', inDays(4));
    await submitButton(page, 'Create task').click();
    await expect(fieldMessage(page, "The deadline can't be before the start.")).toBeVisible();
  });

  test('a person chosen for one role is not offered for the others', async ({ page }) => {
    await page.goto('/assignments/new');
    await pickPerson(page, 'Solver', USERS.user2.name);

    expect(await personOptions(page, 'Coworker', 'Demo User 0')).not.toContain(USERS.user2.name);
    expect(await personOptions(page, 'Informed', 'Demo User 0')).not.toContain(USERS.user2.name);
  });

  test('full valid form creates the assignment with every value', async ({ page }, info) => {
    const name = `Full form ${RUN} ${info.project.name}`;
    await page.goto('/assignments/new');
    await page.getByLabel('Name').fill(name);
    await setDate(page, 'Start', today);
    await setDate(page, 'Deadline', inDays(30));
    await pickPerson(page, 'Solver', USERS.user.name);
    await pickPerson(page, 'Coworker', USERS.user2.name);
    await pickPerson(page, 'Informed', USERS.otherDepartment.name);
    await pickSection(page, 'Accounting');
    await selectCategory(page, 'Budgeting');
    await submitButton(page, 'Create task').click();

    await expect(page).toHaveURL(/\/assignments\/\d+$/);
    await expect(page.getByRole('heading', { name })).toBeVisible();
    const id = Number(page.url().split('/').pop());
    const d = await detail('superAdmin', id);
    expect(d.solverList.map((p) => p.displayName)).toEqual([USERS.user.name]);
    expect(d.coworkers.map((p) => p.displayName)).toEqual([USERS.user2.name]);
    expect(d.informed.map((p) => p.displayName)).toEqual([USERS.otherDepartment.name]);
    expect(d.sections.map((c) => c.name)).toEqual(['Accounting']);
    expect(d.category?.name).toBe('Budgeting');
    expect(d.dateOfExpectedCompletion.slice(0, 10)).toBe(inDays(30));
  });
});

test.describe('a plain user', () => {
  test('is not offered "New task", and a typed link says why instead of a form', async ({ page }) => {
    // Only once the server has answered is a missing button a real "no".
    const answered = page.waitForResponse((r) => r.url().includes('/assignments/can-create') && r.ok());
    await page.goto('/assignments');
    await answered;
    await expect(page.getByRole('heading', { name: 'Tasks' })).toBeVisible();
    await expect(page.getByRole('link', { name: 'New task' })).toHaveCount(0);

    await page.goto('/assignments/new');
    await expect(page.getByText(/You can't create a top-level task/)).toBeVisible();
    await expect(submitButton(page, 'Create task')).toHaveCount(0);
  });
});

test.describe('sub-assignment form', () => {
  test('due date beyond the parent is refused before saving', async ({ page }) => {
    const parent = await createAssignment('superAdmin', {
      name: `Parent UI ${RUN}`, dateStarted: `${today}T00:00:00Z`, dateOfExpectedCompletion: `${inDays(20)}T00:00:00Z`,
      solverGuids: [USERS.user.guid],
    });
    await page.goto(`/assignments/new?parentId=${parent}`);
    await page.getByLabel('Name').fill(`Child UI ${RUN}`);
    await setDate(page, 'Deadline', inDays(21));
    await submitButton(page, 'Create task').click();
    await expect(page.getByText(/The deadline can't be after the parent task's deadline/)).toBeVisible();
  });
});

// Editing is inline on the detail page, at every width.
test.describe('inline edit', () => {
  test.use({ storageState: storageStatePath('superAdmin') });

  test('moving a parent due date before its child shows the server rule in Czech', async ({ page }) => {
    const parent = await createAssignment('superAdmin', {
      name: `Parent edit UI ${RUN}`, dateStarted: `${today}T00:00:00Z`, dateOfExpectedCompletion: `${inDays(40)}T00:00:00Z`,
    });
    await createAssignment('superAdmin', {
      name: `Child edit UI ${RUN}`, parentId: parent,
      dateStarted: `${today}T00:00:00Z`, dateOfExpectedCompletion: `${inDays(30)}T00:00:00Z`,
    });

    await page.goto(`/assignments/${parent}`);
    await page.getByRole('button', { name: 'Edit: Deadline' }).click();
    await setDate(page, 'Deadline', inDays(25));
    await page.getByRole('button', { name: 'Save', exact: true }).click();
    await page.getByRole('button', { name: 'Save without note' }).click();

    await expect(page.getByText(/The deadline can't be before sub-task/)).toBeVisible();
    await expect(page.getByText('One or more validation errors occurred')).toHaveCount(0);
  });

  test('a rename saves in place, with no note asked', async ({ page }, info) => {
    const id = await createAssignment('superAdmin', { name: `Rename ${RUN} ${info.project.name}` });
    const renamed = `Renamed ${RUN} ${info.project.name}`;

    await page.goto(`/assignments/${id}`);
    await page.getByRole('button', { name: 'Rename' }).click();
    await page.getByLabel('Name').fill(renamed);
    await page.getByRole('button', { name: 'Save', exact: true }).click();

    await expect(page.getByRole('heading', { level: 1, name: renamed })).toBeVisible();
  });
});
