import { test, expect, type Locator, type Page } from '@playwright/test';
import { createAssignment } from '../lib/api';
import { RUN, storageStatePath } from '../lib/env';

/**
 * The tree the user described: hundreds of children on the first two levels, and a third level
 * just over the limit. Built once per device project. Each create notifies and mails the whole department,
 * so these run last, in the `bulk-*` projects.
 */
interface Tree { root: number; mid: number; deep: number; leaf: number; small: number; rootName: string }

async function children(parentId: number, count: number, prefix: string) {
  const ids: number[] = [];
  // In batches: the allocation lock serialises them anyway, this just keeps a few in flight.
  for (let start = 1; start <= count; start += 10) {
    const batch = Array.from({ length: Math.min(10, count - start + 1) }, (_, i) =>
      createAssignment('superAdmin', { name: `${prefix} ${String(start + i).padStart(3, '0')}`, parentId }));
    ids.push(...(await Promise.all(batch)));
  }
  return ids;
}

async function buildTree(tag: string): Promise<Tree> {
  const rootName = `Big tree ${tag}`;
  const root = await createAssignment('superAdmin', { name: rootName });
  const level1 = await children(root, 300, `Level 1 ${tag}`);
  const mid = level1[149];
  const level2 = await children(mid, 200, `Level 2 ${tag}`);
  const deep = level2[99];
  const level3 = await children(deep, 25, `Level 3 ${tag}`);
  const small = await createAssignment('superAdmin', { name: `Small tree ${tag}` });
  await children(small, 20, `Small ${tag}`);
  return { root, mid, deep, leaf: level3[12], small, rootName };
}

/** True when the row is fully inside the scroll box's visible part. */
async function visibleInside(row: Locator, box: Locator) {
  const [r, b] = [await row.boundingBox(), await box.boundingBox()];
  return !!r && !!b && r.y >= b.y - 1 && r.y + r.height <= b.y + b.height + 1;
}

const region = (page: Page, name: RegExp) => page.getByRole('region', { name });

test.describe('long sub-assignment lists', () => {
  test.describe.configure({ mode: 'serial', timeout: 240_000 });
  test.use({ storageState: storageStatePath('superAdmin') });
  let tree: Tree;

  test.beforeAll(async ({}, info) => {
    test.setTimeout(240_000);
    tree = await buildTree(`${RUN} ${info.project.name}`);
  });

  test('tree: 300 children scroll in their own box with the count shown', async ({ page }) => {
    await page.goto(`/assignments/${tree.root}/hierarchy`);
    const box = region(page, /^Sub-tasks: Big tree .* \(300\)$/);
    await expect(box).toBeVisible();
    await expect(page.getByText('300 sub-tasks')).toBeVisible();

    const { clientHeight, scrollHeight } = await box.evaluate((el) => ({ clientHeight: el.clientHeight, scrollHeight: el.scrollHeight }));
    expect(clientHeight).toBeLessThanOrEqual(Math.min(12 * 56, (page.viewportSize()?.height ?? 900) * 0.6) + 2);
    expect(scrollHeight).toBeGreaterThan(clientHeight * 5);

    // The last child is reachable by scrolling the box, not the page.
    const last = box.getByRole('listitem').last();
    await last.scrollIntoViewIfNeeded();
    expect(await visibleInside(last, box)).toBe(true);
  });

  // A level loaded whole is sorted in the browser: sort the 300 children by Name, then
  // time flipping the direction, from the click until the first row is the old last one.
  // Reported as an annotation.
  test('tree: re-sorting the 300-child level stays quick', async ({ page }) => {
    await page.goto(`/assignments/${tree.root}/hierarchy`);
    const controls = page.getByRole('group', { name: /^Sort and filter: Big tree / });
    const box = region(page, /^Sub-tasks: Big tree .* \(300\)$/);
    await expect(box).toBeVisible();

    await controls.getByLabel('Sort by').click();
    await page.getByRole('option', { name: 'Name' }).click();
    await expect(box.getByRole('link').first()).toHaveText(/Level 1 .* 001$/);

    const toggle = await controls.getByRole('button', { name: 'Ascending' }).elementHandle();
    const ms = await box.evaluate(async (el, button) => {
      const first = () => el.querySelector('a')?.textContent ?? '';
      const t0 = performance.now();
      (button as HTMLElement).click();
      while (!first().endsWith('300') && performance.now() - t0 < 5000) await new Promise(requestAnimationFrame);
      return performance.now() - t0;
    }, toggle);
    test.info().annotations.push({ type: 'sort 300 (ms)', description: ms.toFixed(0) });
    // 1000 ms is the budget on a developer machine. GitHub's shared runners, running the whole
    // stack beside the browser, took 1206 ms for the same code.
    expect(ms).toBeLessThan(process.env.CI ? 2000 : 1000);
    await expect(box.getByRole('link').first()).toHaveText(/Level 1 .* 300$/);
  });

  test('tree: opening a deep assignment scrolls every long level to the path', async ({ page }) => {
    await page.goto(`/assignments/${tree.leaf}/hierarchy`);

    const level1 = region(page, /^Sub-tasks: Big tree .* \(300\)$/);
    const level2 = region(page, /^Sub-tasks: Level 1 .* 150 \(200\)$/);
    const level3 = region(page, /^Sub-tasks: Level 2 .* 100 \(25\)$/);
    await expect(level3).toBeVisible();

    await expect.poll(() => visibleInside(level1.getByRole('link', { name: /Level 1 .* 150$/ }), level1)).toBe(true);
    await expect.poll(() => visibleInside(level2.getByRole('link', { name: /Level 2 .* 100$/ }), level2)).toBe(true);
    const current = level3.locator('[aria-current="page"]');
    await expect(current).toHaveText(/Level 3 .* 013$/);
    await expect.poll(() => visibleInside(current, level3)).toBe(true);
  });

  test('tree: exactly 20 children stay in the page, no box', async ({ page }) => {
    await page.goto(`/assignments/${tree.small}/hierarchy`);
    await expect(page.getByRole('link', { name: /Small .* 020$/ })).toBeVisible();
    await expect(page.locator('[data-long-list="true"]')).toHaveCount(0);
  });

  test('detail: the sub-assignment table scrolls in its own box under a sticky header', async ({ page }) => {
    await page.goto(`/assignments/${tree.root}`);
    await expect(page.getByText('Sub-tasks (300)')).toBeVisible();
    const box = region(page, /^Sub-tasks \(300\)$/);
    await expect(box).toBeVisible();

    // The box caps the 300 rows; the page's own height says nothing (on a phone every detail section
    // stacks, so the page alone ran past the 4 000 px this used to require).
    const { clientHeight, scrollHeight } = await box.evaluate((el) => ({ clientHeight: el.clientHeight, scrollHeight: el.scrollHeight }));
    expect(clientHeight, 'the 300 rows must not stretch the page').toBeLessThanOrEqual(Math.min(12 * 56, (page.viewportSize()?.height ?? 900) * 0.6) + 2);
    expect(scrollHeight).toBeGreaterThan(clientHeight * 5);

    await box.evaluate((el) => (el.scrollTop = el.scrollHeight));
    const header = box.getByRole('columnheader', { name: 'Name' });
    await expect.poll(() => visibleInside(header, box)).toBe(true);
    // The last row by code (children are created in parallel, so names and codes don't line up).
    await expect.poll(() => visibleInside(box.getByRole('row').last(), box)).toBe(true);
  });

  test('list: expanding a row with 300 children opens them in a box, not 300 list rows', async ({ page }) => {
    // Searching would flatten the list, so scroll to the row the way a user would: the list loads
    // more as it reaches the bottom, and other specs' top-level tasks come first.
    await page.goto('/assignments?sd=1');
    // By the unique name: on a phone the number shares a cell with the name and state.
    const row = page.getByRole('row').filter({ has: page.getByRole('link', { name: tree.rootName, exact: true }) });
    await expect(async () => {
      if (!(await row.isVisible())) await page.getByRole('row').last().scrollIntoViewIfNeeded();
      await expect(row).toBeVisible({ timeout: 1_000 });
    }).toPass({ timeout: 60_000 });
    await row.getByRole('button', { name: 'Expand sub-tasks' }).click();

    const box = region(page, /^Sub-tasks: Big tree .* \(300\)$/);
    await expect(box).toBeVisible();
    await expect(box.getByText('300 sub-tasks').or(page.getByText('300 sub-tasks'))).toBeVisible();
    // The 300 rows scroll inside a capped box (page height says nothing here: the list loads more as it scrolls).
    const { clientHeight, scrollHeight } = await box.evaluate((el) => ({ clientHeight: el.clientHeight, scrollHeight: el.scrollHeight }));
    expect(clientHeight, 'the 300 rows must not stretch the list').toBeLessThanOrEqual(Math.min(12 * 56, (page.viewportSize()?.height ?? 900) * 0.6) + 2);
    expect(scrollHeight).toBeGreaterThan(clientHeight * 5);
  });

  test('detail: 20 sub-assignments render as a plain table', async ({ page }) => {
    await page.goto(`/assignments/${tree.small}`);
    await expect(page.getByText('Sub-tasks (20)')).toBeVisible();
    await expect(page.locator('[data-long-list="true"]')).toHaveCount(0);
  });
});
