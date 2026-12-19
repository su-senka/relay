import { test, expect, type Page } from '@playwright/test';
import { api, createAssignment } from '../lib/api';
import { RUN, DEPARTMENTS, USERS, storageStatePath } from '../lib/env';

/**
 * Lists fit the window: on a desktop the list card ends where the
 * window ends and scrolls its rows itself, so the page does not scroll and the last rows are
 * reached in the card. Without the room (a phone) the page scrolls as before.
 */
test.use({ storageState: storageStatePath('superAdmin') });
test.describe.configure({ mode: 'serial' });

const tag = `Fit ${RUN}`;
let firstId = 0;
let parentId = 0;

test.beforeAll(async () => {
  // More than one 50-row page, so the card has more rows than room.
  for (let i = 1; i <= 60; i++) {
    const id = await createAssignment('superAdmin', { name: `${tag} ${i}`, coworkersGuids: [USERS.superAdmin.guid] });
    if (i === 1) firstId = id;
  }
  // Above 20 sub-tasks the detail page puts them in a box of their own.
  parentId = await createAssignment('superAdmin', { name: `${tag} parent` });
  for (let i = 1; i <= 25; i++)
    await createAssignment('superAdmin', { name: `${tag} sub-task ${i}`, parentId, responsibleGuid: USERS.superAdmin.guid });
});

/** Waits for the measurement (it runs after layout and on every resize), then says whether the page scrolls. */
async function expectPageFits(page: Page) {
  await expect.poll(() => page.evaluate(() => document.documentElement.scrollHeight - window.innerHeight)).toBeLessThanOrEqual(0);
}

const bottomOf = (page: Page, selector: string) =>
  page.locator(selector).first().evaluate((el) => Math.round(el.getBoundingClientRect().bottom));

for (const size of [
  { width: 1280, height: 800 },
  { width: 1920, height: 1080 },
]) {
  test(`Tasks ${size.width}×${size.height}: the page does not scroll, the card does`, async ({ page }) => {
    await page.setViewportSize(size);
    await page.goto(`/assignments?q=${encodeURIComponent(tag)}`);
    const box = page.locator('[data-table-scroll]').first();
    await expect(box.locator('tbody tr[data-row-id]')).toHaveCount(50);

    await expectPageFits(page);
    expect(await box.evaluate((el) => el.scrollHeight > el.clientHeight)).toBe(true);
    // The card ends the shell's padding (48px) above the window's bottom.
    expect(await bottomOf(page, '.MuiPaper-root:has([data-table-scroll])')).toBeGreaterThanOrEqual(size.height - 50);

    // The rest is reached inside the card: scrolling it to the end loads the next page, and its
    // last row then comes into view. (Asserting "row 60 or row 1 is visible" was ambiguous once
    // both pages were loaded, and passed without the next page ever loading.)
    const rows = box.locator('tbody tr[data-row-id]');
    await box.evaluate((el) => el.scrollTo({ top: el.scrollHeight }));
    await expect.poll(() => rows.count()).toBeGreaterThan(50);
    await box.evaluate((el) => el.scrollTo({ top: el.scrollHeight }));
    await expect(rows.last()).toBeInViewport();
    await expectPageFits(page);
  });
}

test('Personal view and Overdue tasks fit too', async ({ page }) => {
  await page.setViewportSize({ width: 1920, height: 1080 });
  await page.goto(`/personal?q=${encodeURIComponent(tag)}`);
  await expect(page.locator('[data-table-scroll] tbody tr[data-row-id]').first()).toBeVisible();
  await expectPageFits(page);

  await page.setViewportSize({ width: 1280, height: 800 });
  await page.goto('/late');
  await expect(page.getByRole('heading', { name: 'Overdue tasks' })).toBeVisible();
  await expectPageFits(page);
});

test('the docked inspector ends with the list card', async ({ page }) => {
  await page.addInitScript(() => window.localStorage.setItem('relay.inspector.docked', '1'));
  await page.setViewportSize({ width: 1920, height: 1080 });
  await page.goto(`/assignments?q=${encodeURIComponent(tag)}&i=${firstId}`);
  const inspector = page.getByRole('region', { name: 'Task preview' });
  await expect(inspector.getByRole('heading', { name: `${tag} 1`, exact: true })).toBeVisible();

  await expectPageFits(page);
  const card = await bottomOf(page, '.MuiPaper-root:has([data-table-scroll])');
  const aside = await inspector.evaluate((el) => Math.round(el.getBoundingClientRect().bottom));
  expect(aside).toBeLessThanOrEqual(card + 1);
});

// With rows to spare, every Admin list ends at the window and scrolls itself.
for (const size of [
  { width: 1280, height: 800 },
  { width: 1280, height: 640 },
]) {
  test(`Admin ${size.width}×${size.height}: a long list scrolls in its card, the page does not`, async ({ page }) => {
    const existing = await api<{ categories: { name: string }[] }>('superAdmin', 'GET', `/categories?departmentId=${DEPARTMENTS.finance.id}`);
    for (let i = existing.categories.filter((c) => c.name.startsWith(`${tag} kat`)).length + 1; i <= 40; i++)
      await api('superAdmin', 'POST', '/categories', { name: `${tag} kat ${i}`, departmentId: DEPARTMENTS.finance.id });

    await page.setViewportSize(size);
    await page.goto('/admin?s=categories');
    const box = page.locator('[data-admin-scroll="fill"]').filter({ has: page.getByRole('list', { name: 'Category' }) });
    await expect(box.getByRole('button', { name: `Edit category ${tag} kat 1`, exact: true })).toBeVisible();

    await expectPageFits(page);
    expect(await box.evaluate((el) => el.scrollHeight > el.clientHeight)).toBe(true);
    // The Admin section list (both groups for a super-admin) must not push the page either.
    await page.goto('/admin?s=departments');
    await expect(page.getByRole('list', { name: 'Departments' })).toBeVisible();
    await expectPageFits(page);
  });
}

// The left menu stays in view while a long page scrolls.
test('the left menu stays put when the page scrolls', async ({ page }) => {
  await page.setViewportSize({ width: 1280, height: 800 });
  await page.goto(`/personal?q=${encodeURIComponent(tag)}`);
  await expect(page.locator('[data-table-scroll] tbody tr[data-row-id]').first()).toBeVisible();
  await page.evaluate(() => window.scrollTo(0, document.documentElement.scrollHeight));
  expect(await page.evaluate(() => window.scrollY)).toBeGreaterThan(0);

  const link = page.getByRole('navigation', { name: 'Main navigation' }).getByRole('link', { name: 'Tasks' });
  await expect(link).toBeInViewport();
});

test('the department picker is capped and scrolls', async ({ page }) => {
  await page.setViewportSize({ width: 1280, height: 800 });
  await page.goto('/dashboard');
  await page.getByRole('button', { name: 'Switch department' }).click();
  const list = page.getByRole('menu', { name: 'Department' });
  await expect(list).toBeVisible();
  const paper = list.locator('xpath=..');
  expect(await paper.evaluate((el) => getComputedStyle(el).maxHeight)).toBe('336px');
  // Computed, not measured: the menu grows in from 75 % scale, so its box is smaller for a moment.
  expect(await paper.evaluate((el) => getComputedStyle(el).width)).toBe('360px');
});

test('Detail: on a tall screen the Sub-tasks box grows to the bottom of the screen', async ({ page }) => {
  await page.setViewportSize({ width: 1920, height: 1440 });
  await page.goto(`/assignments/${parentId}`);
  const box = page.locator('[data-long-list]');
  await expect(box.getByRole('link', { name: `${tag} sub-task 25`, exact: true })).toBeAttached();

  // Taller than its usual twelve rows (672px), down to the shell's padding above the screen's end.
  await expect.poll(() => box.evaluate((el) => Math.round(el.getBoundingClientRect().height))).toBeGreaterThan(672);
  expect(await box.evaluate((el) => Math.round(el.getBoundingClientRect().bottom))).toBeGreaterThanOrEqual(1440 - 50);
});

test('Personal at 1280×800: the role tiles leave under 20rem, so the page scrolls and the card is a screen tall', async ({ page }) => {
  await page.setViewportSize({ width: 1280, height: 800 });
  await page.goto(`/personal?q=${encodeURIComponent(tag)}`);
  const box = page.locator('[data-table-scroll]').first();
  await expect(box.locator('tbody tr[data-row-id]').first()).toBeVisible();

  expect(await page.evaluate(() => document.documentElement.scrollHeight > window.innerHeight)).toBe(true);
  expect(await box.evaluate((el) => getComputedStyle(el).maxHeight)).toBe(`${800 - 56}px`);
});

test('a phone keeps the page scrolling, the card at most a screen tall', async ({ page }) => {
  await page.setViewportSize({ width: 375, height: 667 });
  await page.goto(`/assignments?q=${encodeURIComponent(tag)}`);
  const box = page.locator('[data-table-scroll]').first();
  await expect(box.locator('tbody tr[data-row-id]').first()).toBeVisible();

  expect(await page.evaluate(() => document.documentElement.scrollHeight > window.innerHeight)).toBe(true);
  expect(await box.evaluate((el) => getComputedStyle(el).maxHeight)).toBe(`${667 - 56}px`);
});
