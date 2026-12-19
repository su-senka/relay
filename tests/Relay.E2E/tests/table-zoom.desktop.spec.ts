import { test, expect, type Locator, type Page } from '@playwright/test';
import { createAssignment } from '../lib/api';
import { RUN, USERS, storageStatePath } from '../lib/env';

/**
 * The task table at 200 % zoom: a 640×400 viewport is what
 * a 1280×800 window shows at 200 %. The table never spills out of its card (it scrolls sideways
 * inside it), the header stays over its columns, and loading the next page moves no column.
 */
test.use({ storageState: storageStatePath('superAdmin'), viewport: { width: 640, height: 400 } });
test.describe.configure({ mode: 'serial' });

const tag = `Zoom ${RUN}`;
const longName = (i: number) => `${tag} ${i} task with a long name that does not fit on one row of the table`;
let parentId = 0;

test.beforeAll(async () => {
  // One page is 50 rows: 55 makes "Load more" append a second page.
  for (let i = 1; i <= 55; i++)
    await createAssignment('superAdmin', { name: longName(i), coworkersGuids: i <= 3 ? [USERS.superAdmin.guid] : [] });
  parentId = await createAssignment('superAdmin', { name: `${tag} parent` });
  for (let i = 1; i <= 2; i++) await createAssignment('superAdmin', { name: longName(100 + i), parentId, responsibleGuid: USERS.superAdmin.guid });
});

/** Left edges of the header cells and of the first row's cells that are shown. */
async function layout(box: Locator) {
  return box.evaluate((el) => {
    const shown = (cells: Element[]) =>
      cells.filter((c) => getComputedStyle(c).display !== 'none').map((c) => Math.round(c.getBoundingClientRect().left));
    const card = el.closest('.MuiPaper-root')!.getBoundingClientRect();
    const own = el.getBoundingClientRect();
    return {
      insideCard: own.left >= card.left - 1 && own.right <= card.right + 1,
      scrollsSideways: el.scrollWidth > el.clientWidth,
      head: shown([...el.querySelectorAll('thead th')]),
      firstRow: shown([...el.querySelector('tbody tr')!.querySelectorAll('td')]),
    };
  });
}

async function tableBox(page: Page) {
  const box = page.locator('[data-table-scroll]').first();
  await expect(box.locator('tbody tr').first()).toBeVisible();
  return box;
}

test('Tasks: the table scrolls inside its card, header over its columns, steady on "Load more"', async ({ page }) => {
  await page.goto(`/assignments?q=${encodeURIComponent(tag)}`);
  const box = await tableBox(page);
  await expect(box.getByRole('link', { name: longName(1) }).or(box.getByRole('link', { name: longName(55) }))).toBeVisible();

  const before = await layout(box);
  expect(before.insideCard).toBe(true);
  expect(before.scrollsSideways).toBe(true);
  expect(before.head).toEqual(before.firstRow);

  const rows = box.locator('tbody tr[data-row-id]');
  await expect(rows).toHaveCount(50);
  await box.evaluate((el) => el.scrollTo({ top: el.scrollHeight }));
  // The tree of matches: the 55, the sub-tasks' parent and its two sub-tasks, which match too.
  await expect(rows).toHaveCount(58);

  await box.evaluate((el) => el.scrollTo({ top: 0 }));
  const after = await layout(box);
  expect(after.head).toEqual(before.head);
  expect(after.insideCard).toBe(true);
});

test('Personal: the table stays inside its card', async ({ page }) => {
  await page.goto('/personal');
  const r = await layout(await tableBox(page));
  expect(r.insideCard).toBe(true);
  expect(r.head).toEqual(r.firstRow);
});

test('Detail: Sub-tasks stay inside their card', async ({ page }) => {
  await page.goto(`/assignments/${parentId}`);
  const box = await tableBox(page);
  await expect(box.getByRole('link', { name: longName(101) })).toBeAttached();
  const r = await layout(box);
  expect(r.insideCard).toBe(true);
  expect(r.head).toEqual(r.firstRow);
});
