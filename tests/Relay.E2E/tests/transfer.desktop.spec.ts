import { test, expect, type Page } from '@playwright/test';
import { api, createAssignment, detail } from '../lib/api';
import { NEXT, RUN, USERS, DEPARTMENTS, YEAR, storageStatePath, yy } from '../lib/env';

test.use({ storageState: storageStatePath('superAdmin') });
test.describe.configure({ mode: 'serial' });

const nextYearCode = (code: string) => code.replace(new RegExp(`^(\\d+) ${yy(YEAR)} `), `$1 ${yy(NEXT)} `);

async function nextYearTask(code: string) {
  const base = await api<{ id: number; code: string; name: string }[]>('superAdmin', 'GET', `/assignments/primarybase/${NEXT}/${DEPARTMENTS.finance.id}`);
  return base.find((a) => a.code === code);
}

/**
 * Finds the task and picks it. The search applies 300 ms after typing and the list then shrinks under
 * the pointer: a click in that window presses "Select" in one place and releases it in another, so no
 * click happens (seen on CI). Wait until every row left is the task before clicking.
 */
async function pick(page: Page, name: string) {
  await page.getByLabel('Search tasks').fill(name);
  await expect(page.getByRole('list', { name: `Tasks of ${YEAR}` }).getByRole('listitem').filter({ hasNotText: name })).toHaveCount(0);
  await page.getByRole('button', { name: `Pick ${name} to move` }).click();
}

async function transferViaUi(page: Page, name: string) {
  await page.goto('/admin?s=transfer');
  await pick(page, name);
  await page.getByRole('button', { name: new RegExp(`^Move 1 task to ${NEXT}$`) }).click();
  await page.getByRole('dialog').getByRole('button', { name: 'Move', exact: true }).click();
}

test('a task moves to the next year with its number, text and tags, starting at 0 %', async ({ page }) => {
  const name = `Transfer ${RUN}`;
  const id = await createAssignment('superAdmin', {
    name, description: '<p>Text to move</p>', tags: [{ id: 0, name: `tag-${RUN}` }],
  });
  const code = (await detail('superAdmin', id)).code;

  await transferViaUi(page, name);
  await expect(page.getByText(`1 task moved to ${NEXT}.`)).toBeVisible();

  const moved = await nextYearTask(nextYearCode(code));
  expect(moved, `no ${NEXT} task with ${nextYearCode(code)}`).toBeDefined();
  const d = await detail('superAdmin', moved!.id);
  expect(d.name).toBe(name);
  expect(d.description).toContain('Text to move');
  expect(d.tags.map((t) => t.name)).toContain(`tag-${RUN}`);
  expect(d.percentFinished).toBe(0);
  expect(d.dateStarted.slice(0, 10)).toBe(`${NEXT}-01-01`);
  expect(d.dateOfExpectedCompletion.slice(0, 10)).toBe(`${NEXT}-12-31`);
});

async function nextYearTaskNamed(name: string) {
  const base = await api<{ id: number; code: string; name: string }[]>('superAdmin', 'GET', `/assignments/primarybase/${NEXT}/${DEPARTMENTS.finance.id}`);
  return base.find((a) => a.name === name);
}

test('a number already taken next year is never overwritten: the moved task gets a new one', async ({ page }) => {
  const name = `Transfer conflict ${RUN}`;
  const id = await createAssignment('superAdmin', { name });
  const target = nextYearCode((await detail('superAdmin', id)).code);
  // A user takes a number the only way the API allows: through a reservation.
  const squatNumber = Number(target.split(' ')[2]);
  await api('superAdmin', 'POST', '/reservations', {
    reservedNumber: squatNumber, departmentId: DEPARTMENTS.finance.id, assignment: null, owner: USERS.superAdmin.guid, note: `E2E ${RUN}`, year: NEXT,
  });
  const reserved = await api<{ reservations: { guid: string; number: number }[] }>(
    'superAdmin', 'GET', `/reservations?departmentId=${DEPARTMENTS.finance.id}&year=${NEXT}`);
  const squatter = await createAssignment('superAdmin', {
    name: `Obsazeno ${RUN}`, year: NEXT, reservedNumberGuid: reserved.reservations.find((r) => r.number === squatNumber)!.guid,
    dateStarted: `${NEXT}-01-01T00:00:00Z`, dateOfExpectedCompletion: `${NEXT}-06-30T00:00:00Z`,
  });

  // The check comes first: the confirmation says which number changes.
  await page.goto('/admin?s=transfer');
  await pick(page, name);
  await page.getByRole('button', { name: new RegExp(`^Move 1 task to ${NEXT}$`) }).click();
  const confirm = page.getByRole('dialog', { name: `Move 1 task to ${NEXT}?` });
  await expect(confirm).toContainText(`${(await detail('superAdmin', id)).code} → `);
  await expect(confirm.getByRole('button', { name: /Overwrite/ })).toHaveCount(0);

  // Cancel: nothing moves.
  await confirm.getByRole('button', { name: 'Cancel' }).click();
  expect(await nextYearTaskNamed(name)).toBeUndefined();

  await page.getByRole('button', { name: new RegExp(`^Move 1 task to ${NEXT}$`) }).click();
  await confirm.getByRole('button', { name: 'Move', exact: true }).click();
  await expect(page.getByText(`1 task moved to ${NEXT}.`)).toBeVisible();

  const moved = await nextYearTaskNamed(name);
  expect(moved).toBeDefined();
  expect(moved!.code).not.toBe(target);
  expect((await nextYearTask(target))?.id).toBe(squatter);
});

test('a reserved number is shown, and the reservation passes to the moved task', async ({ page }) => {
  const name = `Transfer reservation ${RUN}`;
  const id = await createAssignment('superAdmin', { name });
  const target = nextYearCode((await detail('superAdmin', id)).code);
  const number = Number(target.split(' ')[2]);
  await api('superAdmin', 'POST', '/reservations', {
    reservedNumber: number, departmentId: DEPARTMENTS.finance.id, assignment: null, owner: USERS.superAdmin.guid, note: 'E2E transfer', year: NEXT,
  });

  await page.goto('/admin?s=transfer');
  await pick(page, name);
  await page.getByRole('button', { name: new RegExp(`^Move 1 task to ${NEXT}$`) }).click();
  const confirm = page.getByRole('dialog', { name: `Move 1 task to ${NEXT}?` });
  await expect(confirm).toContainText(`${target} is a reserved number in ${NEXT}`);
  await confirm.getByRole('button', { name: 'Move', exact: true }).click();
  await expect(page.getByText(`1 task moved to ${NEXT}.`)).toBeVisible();

  const moved = await nextYearTask(target);
  expect(moved?.name).toBe(name);
  const reservations = await api<{ reservations: { number: number; assignmentId: number | null }[] }>(
    'superAdmin', 'GET', `/reservations?departmentId=${DEPARTMENTS.finance.id}&year=${NEXT}`);
  expect(reservations.reservations.find((r) => r.number === number)?.assignmentId).toBe(moved!.id);
});

test('the single-task move on the detail page really moves it', async ({ page }) => {
  const name = `Carry over from detail ${RUN}`;
  const id = await createAssignment('superAdmin', { name });
  const target = nextYearCode((await detail('superAdmin', id)).code);

  await page.goto(`/assignments/${id}`);
  await page.getByRole('button', { name: 'More actions' }).click();
  await page.getByRole('menuitem', { name: /next year/ }).click();
  await page.getByRole('dialog').getByRole('button', { name: 'Carry over' }).click();
  await expect(page.getByText('Task carried over to the next year.')).toBeVisible();
  expect((await nextYearTask(target))?.name).toBe(name);
});
