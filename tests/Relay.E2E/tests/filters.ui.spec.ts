import { test, expect, type Page } from '@playwright/test';
import { api, createAssignment, detail, editAssignment, review } from '../lib/api';
import { RUN, USERS, DEPARTMENTS, storageStatePath } from '../lib/env';
import { pickPerson } from '../lib/form';

/**
 * A small, fully known dataset under one tag per run and device, so every filter can be checked
 * against the exact set it must return, whatever else the database holds.
 */
const day = (n: number) => new Date(Date.now() + n * 86_400_000).toISOString().slice(0, 10);
const at = (n: number) => `${day(n)}T00:00:00Z`;

type Key = 'A' | 'B' | 'C' | 'D' | 'E' | 'F' | 'G';
interface Data { tagId: number; section2: number; cat1: number; cat2: number; prefix: string; ids: Record<Key, number>; codes: Record<Key, string> }

async function build(prefix: string): Promise<Data> {
  const tag = `flt-${prefix}`.replace(/\s/g, '-');
  await api('superAdmin', 'POST', '/sections', { name: `Section ${prefix}`, departmentId: DEPARTMENTS.finance.id });
  const sections = await api<{ sections: { id: number; name: string }[] }>('superAdmin', 'GET', `/sections?departmentId=${DEPARTMENTS.finance.id}`);
  const section2 = sections.sections.find((c) => c.name === `Section ${prefix}`)!.id;
  const section1 = sections.sections.find((c) => c.name === 'Accounting')!.id;
  // Seeded ids follow the insert order, which is not guaranteed: look the general staff's
  // categories up by name (a task's category must belong to its department).
  const cats = await api<{ categories: { id: number; name: string }[] }>('superAdmin', 'GET', `/categories?departmentId=${DEPARTMENTS.finance.id}`);
  const cat1 = cats.categories.find((c) => c.name === 'Budgeting')!.id;
  const cat2 = cats.categories.find((c) => c.name === 'Logistika')!.id;

  const make = (key: Key, o: Record<string, unknown>, tags: { id: number; name: string }[]) =>
    createAssignment('superAdmin', { name: `${prefix} ${key}`, tags, dateStarted: at(-10), ...o });

  const A = await make('A', { solverGuids: [USERS.user.guid], categoryId: cat1, sectionIds: [section1], dateOfExpectedCompletion: at(5) }, [{ id: 0, name: tag }]);
  const tagId = (await detail('superAdmin', A)).tags[0].id;
  const t = [{ id: tagId, name: tag }];
  const ids: Record<Key, number> = {
    A,
    B: await make('B', { solverGuids: [USERS.user2.guid], coworkersGuids: [USERS.user.guid], categoryId: cat2, sectionIds: [section1], dateOfExpectedCompletion: at(20) }, t),
    C: await make('C', { solverGuids: [USERS.user.guid], coworkersGuids: [USERS.user2.guid], categoryId: cat2, sectionIds: [section2], dateOfExpectedCompletion: at(10) }, t),
    D: await make('D', { solverGuids: [USERS.user2.guid], categoryId: cat1, sectionIds: [section2], dateOfExpectedCompletion: at(-5) }, t),
    E: await make('E', { solverGuids: [USERS.user.guid], categoryId: cat1, sectionIds: [section1], dateOfExpectedCompletion: at(30) }, t),
    F: await make('F', { solverGuids: [USERS.user2.guid], categoryId: cat1, sectionIds: [section1], dateOfExpectedCompletion: at(25) }, t),
    G: await make('G', { solverGuids: [USERS.user.guid], categoryId: cat1, sectionIds: [section1], dateOfExpectedCompletion: at(15) }, t),
  };

  await editAssignment('superAdmin', ids.E, { state: 2 });
  await editAssignment('superAdmin', ids.F, { percentFinished: 100 });
  await review('user2', ids.F, 0);
  await review('superAdmin', ids.F, 1);
  await editAssignment('superAdmin', ids.G, { percentFinished: 100 });
  await review('user', ids.G, 0);

  const codes = {} as Record<Key, string>;
  for (const k of Object.keys(ids) as Key[]) codes[k] = (await detail('superAdmin', ids[k])).code;
  return { tagId, section2, cat1, cat2, prefix, ids, codes };
}

/** The dataset rows the list shows, by key; waits until the list has settled on them. */
async function shown(page: Page, data: Data): Promise<Key[]> {
  const table = page.getByRole('table', { name: 'Tasks' }).first();
  await expect(table.or(page.getByText(/No task matches|No tasks/))).toBeVisible();
  await expect(page.locator('[aria-busy="true"]')).toHaveCount(0);
  const names = await table.getByRole('link').allTextContents().catch(() => [] as string[]);
  return names
    .map((n) => n.trim())
    .filter((n) => n.startsWith(`${data.prefix} `))
    .map((n) => n.slice(data.prefix.length + 1) as Key)
    .sort();
}

async function expectShown(page: Page, data: Data, query: string, expected: Key[]) {
  await page.goto(`/assignments?tg=${data.tagId}${query}`);
  await expect.poll(() => shown(page, data), { message: query }).toEqual([...expected].sort());
}

test.describe('assignment list filters', () => {
  test.describe.configure({ mode: 'serial', timeout: 120_000 });
  test.use({ storageState: storageStatePath('superAdmin') });
  let data: Data;

  test.beforeAll(async ({}, info) => {
    test.setTimeout(120_000);
    data = await build(`F${RUN}${info.project.name}`);
  });

  // "All" is every state, canceled included (the counts add up to it); "Canceled" is its own segment.
  test('tag alone: every state, canceled included', async ({ page }) => {
    await expectShown(page, data, '', ['A', 'B', 'C', 'D', 'E', 'F', 'G']);
  });

  test('state segments, Canceled included', async ({ page }) => {
    await expectShown(page, data, '&s=2', ['E']);
    await expectShown(page, data, '&s=1', ['F']);
    await expectShown(page, data, '&s=3', ['G']);
    await expectShown(page, data, '&s=4', ['D']);
    await page.goto(`/assignments?tg=${data.tagId}&s=0`);
    await expect.poll(() => shown(page, data)).toEqual(expect.arrayContaining(['A', 'B', 'C']));
    expect(await shown(page, data)).not.toEqual(expect.arrayContaining(['E']));
    expect(await shown(page, data)).not.toContain('F');
    expect(await shown(page, data)).not.toContain('G');
  });

  test('solver, coworker, category, section', async ({ page }) => {
    await expectShown(page, data, `&sg=${USERS.user.guid}&sn=x`, ['A', 'C', 'E', 'G']);
    await expectShown(page, data, `&cg=${USERS.user.guid}&cn=x`, ['B']);
    await expectShown(page, data, `&cat=${data.cat2}`, ['B', 'C']);
    await expectShown(page, data, `&ctr=${data.section2}`, ['C', 'D']);
  });

  test('deadline range and combinations', async ({ page }) => {
    await expectShown(page, data, `&df=${day(8)}&dt=${day(22)}`, ['B', 'C', 'G']);
    await expectShown(page, data, `&sg=${USERS.user.guid}&sn=x&cat=${data.cat1}`, ['A', 'E', 'G']);
    await expectShown(page, data, `&cat=${data.cat2}&ctr=${data.section2}&df=${day(8)}&dt=${day(22)}`, ['C']);
  });

  test('search by name and by number with or without spaces', async ({ page }) => {
    await expectShown(page, data, `&q=${encodeURIComponent(`${data.prefix} C`)}`, ['C']);
    await expectShown(page, data, `&q=${encodeURIComponent(data.codes.C)}`, ['C']);
    await expectShown(page, data, `&q=${encodeURIComponent(data.codes.C.replace(/\s/g, ''))}`, ['C']);
  });

  // "Task number" matches the start of the number after the department-code group, spaces ignored.
  test('task number prefix, without the department code', async ({ page }) => {
    const afterDepartment = data.codes.C.replace(/^\S+\s+/, '');
    await expectShown(page, data, `&cp=${encodeURIComponent(afterDepartment)}`, ['C']);
    await expectShown(page, data, `&cp=${encodeURIComponent(afterDepartment.replace(/\s/g, ''))}*`, ['C']);
  });

  test('filters from the Filtry panel show as chips and come off again', async ({ page }) => {
    await page.goto(`/assignments?tg=${data.tagId}`);
    await page.getByRole('button', { name: /^Filtry/ }).click();
    await pickPerson(page, 'Solver', USERS.user.name);
    await page.keyboard.press('Escape');
    await expect(page).toHaveURL(new RegExp(`sg=${USERS.user.guid}`));
    await expect.poll(() => shown(page, data)).toEqual(['A', 'C', 'E', 'G']);

    const chips = page.getByRole('group', { name: 'Active filters' }).or(page.locator('[aria-label="Active filters"]'));
    const solverChip = chips.getByRole('button', { name: new RegExp(USERS.user.name) });
    await expect(solverChip).toBeVisible();
    await solverChip.locator('svg').last().click();
    await expect(page).not.toHaveURL(/sg=/);
    await expect.poll(() => shown(page, data)).toEqual(['A', 'B', 'C', 'D', 'E', 'F', 'G']);
  });
});
