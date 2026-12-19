import { test, expect, type Page } from '@playwright/test';
import { createAssignment } from '../lib/api';
import { RUN, USERS, YEAR, storageStatePath } from '../lib/env';

/**
 * Hierarchie task: each opened level sorts and filters on its own (QA roadmap,
 * item 17). Three sub-tasks created out of name order, with different deadlines.
 */
test.use({ storageState: storageStatePath('superAdmin') });

const tag = `Level ${RUN}`;
const parentName = `${tag} parent`;
let parentId = 0;

test.beforeAll(async () => {
  parentId = await createAssignment('superAdmin', { name: parentName });
  for (const [name, due] of [['Gama', `${YEAR}-11-20`], ['Alfa', `${YEAR}-12-31`], ['Beta', `${YEAR}-12-10`]])
    await createAssignment('superAdmin', {
      name: `${tag} ${name}`,
      parentId,
      responsibleGuid: USERS.superAdmin.guid,
      dateOfExpectedCompletion: `${due}T00:00:00Z`,
    });
});

const names = (page: Page) =>
  page
    .getByRole('list', { name: `Sub-tasks: ${parentName}` })
    .getByRole('link')
    .allTextContents()
    .then((all) => all.map((n) => n.replace(`${tag} `, '')));

test('a level sorts by Name and Deadline, and filters by text and Deadline', async ({ page }) => {
  await page.goto(`/assignments/${parentId}/hierarchy`);
  const controls = page.getByRole('group', { name: `Sort and filter: ${parentName}` });
  await expect(controls).toBeVisible();
  await expect.poll(() => names(page)).toEqual(['Gama', 'Alfa', 'Beta']); // Number ↑

  await controls.getByLabel('Sort by').click();
  await page.getByRole('option', { name: 'Name' }).click();
  await expect.poll(() => names(page)).toEqual(['Alfa', 'Beta', 'Gama']);

  await controls.getByLabel('Sort by').click();
  await page.getByRole('option', { name: 'Deadline' }).click();
  await controls.getByRole('button', { name: 'Ascending' }).click();
  await expect.poll(() => names(page)).toEqual(['Alfa', 'Beta', 'Gama']);

  await controls.getByRole('button', { name: 'Filtr' }).click();
  await controls.getByLabel('Due to').fill(`${YEAR}-12-10`);
  await expect.poll(() => names(page)).toEqual(['Beta', 'Gama']);
  await expect(controls.getByText('2 z 3')).toBeVisible();

  await controls.getByLabel('Name or number').fill('gam');
  await expect.poll(() => names(page)).toEqual(['Gama']);

  await controls.getByRole('button', { name: 'Clear filter' }).click();
  await expect.poll(() => names(page)).toEqual(['Alfa', 'Beta', 'Gama']);
});

test('at phone width the controls stay inside the card', async ({ page }) => {
  await page.setViewportSize({ width: 375, height: 800 });
  await page.goto(`/assignments/${parentId}/hierarchy`);
  const controls = page.getByRole('group', { name: `Sort and filter: ${parentName}` });
  await controls.getByRole('button', { name: 'Filtr' }).click();
  const fits = await controls.evaluate((el) => {
    const card = el.closest('.MuiPaper-root')!.getBoundingClientRect();
    return [...el.querySelectorAll('*')].every((c) => c.getBoundingClientRect().right <= card.right + 1);
  });
  expect(fits).toBe(true);
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBe(true);
});

// Text at 200 % the way a person sets it (the browser's default font size, not `html { font-size }`),
// in dark mode: the open filter fits its card and the page never scrolls sideways. Chromium only.
test('dark mode with browser text at 200 %: the open filter fits its card', async ({ page, browserName }) => {
  test.skip(browserName !== 'chromium', 'the default font size is set over CDP');
  const cdp = await page.context().newCDPSession(page);
  await cdp.send('Page.setFontSizes', { fontSizes: { standard: 32, fixed: 26 } });
  await page.emulateMedia({ colorScheme: 'dark' });
  await page.setViewportSize({ width: 1280, height: 900 });

  await page.goto(`/assignments/${parentId}/hierarchy`);
  expect(await page.evaluate(() => parseFloat(getComputedStyle(document.documentElement).fontSize))).toBe(32);
  const controls = page.getByRole('group', { name: `Sort and filter: ${parentName}` });
  await controls.getByRole('button', { name: 'Filtr' }).click();
  await expect(controls.getByLabel('Due to')).toBeVisible();

  const clipped = await controls.evaluate((el) => {
    const card = el.closest('.MuiPaper-root')!.getBoundingClientRect();
    // MUI's outline notch (`fieldset > legend`) holds a hidden copy of the label and clips it on purpose.
    return [...el.querySelectorAll<HTMLElement>('*')]
      .filter((c) => getComputedStyle(c).visibility !== 'hidden' && !c.closest('legend'))
      .filter((c) => c.getBoundingClientRect().right > card.right + 1 || (c.scrollWidth > c.clientWidth + 1 && getComputedStyle(c).overflowX === 'hidden'))
      .map((c) => c.textContent?.trim() || c.getAttribute('aria-label') || c.tagName);
  });
  expect(clipped).toEqual([]);
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBe(true);

  const path = test.info().outputPath('hierarchy-level-dark-200.png');
  await page.screenshot({ path }); // not fullPage: in Chromium that resets the CDP font size to 16 px
  await test.info().attach('hierarchy-level-dark-200', { path, contentType: 'image/png' });
});
