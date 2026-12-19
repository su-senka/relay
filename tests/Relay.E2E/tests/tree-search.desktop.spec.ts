import { test, expect } from '@playwright/test';
import { createAssignment } from '../lib/api';
import { RUN, storageStatePath } from '../lib/env';

/**
 * The tree of matches: with "Flat list" off, a search shows each
 * match under its ancestors, which are muted; the level buttons open and close the tree a level
 * at a time; on, the same search is today's flat list.
 */
test.use({ storageState: storageStatePath('superAdmin') });
test.describe.configure({ mode: 'serial' });

const word = `Jehla${RUN}`;
const names = { root: `Tree ${RUN}`, branch: `Branch ${RUN}`, sibling: `Sibling ${RUN}`, leaf: `Leaf ${word}` };

test.beforeAll(async () => {
  const root = await createAssignment('superAdmin', { name: names.root });
  const branch = await createAssignment('superAdmin', { name: names.branch, parentId: root });
  await createAssignment('superAdmin', { name: names.sibling, parentId: root });
  await createAssignment('superAdmin', { name: names.leaf, parentId: branch });
});

test('a level-3 match comes under its muted ancestors, with the search marked', async ({ page }) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  await page.goto(`/assignments?q=${encodeURIComponent(word.toLowerCase())}`);
  const table = page.locator('[data-table-scroll]');

  const leaf = table.getByRole('link', { name: names.leaf, exact: true });
  await expect(leaf).toBeVisible();
  await expect(leaf.locator('mark')).toHaveText(word);
  await expect(page.getByText('1 matching task', { exact: true })).toBeVisible();

  for (const name of [names.root, names.branch])
    await expect(table.getByRole('link', { name, exact: true })).toHaveCSS('font-weight', '400');
  await expect(leaf).toHaveCSS('font-weight', '500');
  // Only the path to the match: the root's other child waits until the root is opened by hand.
  await expect(table.getByRole('link', { name: names.sibling, exact: true })).toHaveCount(0);
});

test('the level buttons close and open the tree one level at a time', async ({ page }) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  await page.goto(`/assignments?q=${encodeURIComponent(word)}`);
  const table = page.locator('[data-table-scroll]');
  const link = (name: string) => table.getByRole('link', { name, exact: true });
  await expect(link(names.leaf)).toBeVisible();

  const collapse = page.getByRole('button', { name: 'Collapse a level' });
  const expand = page.getByRole('button', { name: 'Expand a level' });
  await collapse.click();
  await expect(link(names.leaf)).toHaveCount(0);
  await expect(link(names.branch)).toBeVisible();
  await collapse.click();
  await expect(link(names.branch)).toHaveCount(0);
  await expect(collapse).toBeDisabled();

  // Opened by the button, a node shows every child, the ones the search did not bring muted.
  await expand.click();
  await expect(link(names.sibling)).toBeVisible();
  await expect(link(names.sibling)).toHaveCSS('font-weight', '400');
  await expect(link(names.leaf)).toHaveCount(0);
  await expand.click();
  await expect(link(names.leaf)).toBeVisible();
});

test('"Flat list" shows the same search as one flat list', async ({ page }) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  await page.goto(`/assignments?q=${encodeURIComponent(word)}`);
  await expect(page.locator('[data-table-scroll]').getByRole('link', { name: names.root, exact: true })).toBeVisible();

  await page.getByRole('switch', { name: 'Flat list' }).click();
  const table = page.locator('[data-table-scroll]');
  await expect(table.getByRole('link', { name: names.root, exact: true })).toHaveCount(0);
  await expect(table.getByRole('link', { name: names.leaf, exact: true })).toBeVisible();
  await expect(table.getByText(new RegExp(`› ${names.branch}$`))).toBeVisible();
});

test("Personal view: off, the person\'s tasks come as a tree", async ({ page }) => {
  await page.setViewportSize({ width: 1920, height: 1080 });
  await page.goto(`/personal?q=${encodeURIComponent(word)}&sub=0`);
  const table = page.locator('[data-table-scroll]');
  await expect(table.getByRole('link', { name: names.leaf, exact: true })).toBeVisible();
  await expect(table.getByRole('link', { name: names.root, exact: true })).toBeVisible();
  await expect(page.getByText('1 matching task', { exact: true })).toBeVisible();
});
