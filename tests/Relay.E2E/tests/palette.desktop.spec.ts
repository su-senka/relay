import { test, expect, type Page } from '@playwright/test';
import { createAssignment, detail, editAssignment, review } from '../lib/api';
import { RUN, USERS, storageStatePath } from '../lib/env';

/**
 * Screenshots of the status palette for a person to look
 * at: list, dashboard, hierarchy and detail, light and dark. No pixel assertions; the images land
 * in this test's output folder (test-results/…) and in the HTML report.
 *
 * One parent with a sub-task in every status: Ongoing, Due soon, Overdue, In review,
 * Completed, Canceled.
 */
test.use({ storageState: storageStatePath('superAdmin'), viewport: { width: 1440, height: 1000 } });

const day = (n: number) => new Date(Date.now() + n * 86_400_000).toISOString().slice(0, 10);
const at = (n: number) => `${day(n)}T00:00:00Z`;

const prefix = `Paleta ${RUN}`;
let parentId = 0;
let tagId = 0;

test.beforeAll(async () => {
  parentId = await createAssignment('superAdmin', {
    name: `${prefix} parent`,
    dateStarted: at(-20),
    dateOfExpectedCompletion: at(40),
    tags: [{ id: 0, name: `pal-${RUN}`.replace(/\s/g, '-') }],
  });
  tagId = (await detail('superAdmin', parentId)).tags[0].id;
  const tags = [{ id: tagId, name: `pal-${RUN}`.replace(/\s/g, '-') }];
  const sub = (name: string, due: number) =>
    createAssignment('superAdmin', {
      name: `${prefix} ${name}`,
      parentId,
      tags,
      responsibleGuid: USERS.superAdmin.guid,
      solverGuids: [USERS.user.guid],
      dateStarted: at(-20),
      dateOfExpectedCompletion: at(due),
    });

  await sub('Ongoing', 20);
  await sub('Due soon', 2);
  await sub('Overdue', -4);
  const inReview = await sub('In review', 10);
  const done = await sub('Completed', 12);
  const canceled = await sub('Canceled', 14);

  await editAssignment('superAdmin', inReview, { percentFinished: 100 });
  await review('user', inReview, 0);
  await editAssignment('superAdmin', done, { percentFinished: 100 });
  await review('user', done, 0);
  await review('superAdmin', done, 1);
  await editAssignment('superAdmin', canceled, { state: 2 });
});

async function settle(page: Page) {
  await expect(page.locator('[aria-busy="true"]')).toHaveCount(0);
  await expect(page.locator('.MuiSkeleton-root')).toHaveCount(0);
  await page.evaluate(() => document.fonts.ready);
}

async function shoot(page: Page, name: string) {
  await settle(page);
  const path = test.info().outputPath(`${name}.png`);
  await page.screenshot({ path, fullPage: true });
  await test.info().attach(name, { path, contentType: 'image/png' });
}

/** As `shoot`, but without `fullPage`: in Chromium a full-page shot resets the font size set over
 * CDP to 16 px, so the window is made as tall as the page instead. */
async function shootTall(page: Page, name: string) {
  await settle(page);
  const size = page.viewportSize()!;
  const height = await page.evaluate(() => document.documentElement.scrollHeight);
  await page.setViewportSize({ width: size.width, height: Math.max(size.height, height) });
  const path = test.info().outputPath(`${name}.png`);
  await page.screenshot({ path });
  await test.info().attach(name, { path, contentType: 'image/png' });
  await page.setViewportSize(size);
}

for (const scheme of ['light', 'dark'] as const) {
  test(`status palette, ${scheme}`, async ({ page }) => {
    await page.emulateMedia({ colorScheme: scheme });

    await page.goto(`/assignments?tg=${tagId}&sub=1`);
    await expect(page.getByRole('link', { name: `${prefix} Overdue` }).first()).toBeVisible();
    await shoot(page, `${scheme}-1-list`);

    await page.goto('/dashboard');
    await expect(page.getByRole('heading', { level: 1 }).or(page.getByRole('heading', { level: 2 })).first()).toBeVisible();
    await shoot(page, `${scheme}-2-dashboard`);

    await page.goto(`/assignments/${parentId}/hierarchy`);
    await expect(page.getByRole('link', { name: `${prefix} Canceled` })).toBeVisible();
    await shoot(page, `${scheme}-3-hierarchy`);

    await page.goto(`/assignments/${parentId}`);
    await expect(page.getByText(`${prefix} In review`).first()).toBeVisible();
    await shoot(page, `${scheme}-4-detail`);
  });
}

/**
 * The same screens at phone width (375 px) and with browser text at 200 % (the default font size set
 * over CDP, as a person sets it, not `html { font-size }`), light and dark. The page
 * never scrolls sideways; at 375 px the overdue row's folded line carries the date and the days late.
 * Screenshots go to the report for a person to look at.
 */
const layouts = [
  { name: '375', viewport: { width: 375, height: 812 }, fontPx: 0 },
  { name: 'text200', viewport: { width: 1280, height: 900 }, fontPx: 32 },
] as const;

for (const layout of layouts) {
  for (const scheme of ['light', 'dark'] as const) {
    test(`screens at ${layout.name}, ${scheme}`, async ({ page, browserName }) => {
      test.skip(layout.fontPx > 0 && browserName !== 'chromium', 'the default font size is set over CDP');
      if (layout.fontPx > 0) {
        const cdp = await page.context().newCDPSession(page);
        await cdp.send('Page.setFontSizes', { fontSizes: { standard: layout.fontPx, fixed: Math.round(layout.fontPx * 0.8) } });
      }
      await page.setViewportSize(layout.viewport);
      await page.emulateMedia({ colorScheme: scheme });

      const screens: [string, string, (p: Page) => Promise<void>][] = [
        ['1-list', `/assignments?tg=${tagId}&sub=1`, (p) => expect(p.getByRole('link', { name: `${prefix} Overdue` }).first()).toBeVisible()],
        ['2-dashboard', '/', (p) => expect(p.getByRole('heading', { level: 1 }).or(p.getByRole('heading', { level: 2 })).first()).toBeVisible()],
        ['3-hierarchy', `/assignments/${parentId}/hierarchy`, (p) => expect(p.getByRole('link', { name: `${prefix} Canceled` })).toBeVisible()],
        ['4-detail', `/assignments/${parentId}`, (p) => expect(p.getByText(`${prefix} In review`).first()).toBeVisible()],
        ['5-person', `/people/${USERS.user.guid}`, (p) => expect(p.getByRole('heading', { level: 1 }).or(p.getByRole('heading', { level: 2 })).first()).toBeVisible()],
        ['6-personal', '/personal', (p) => expect(p.getByRole('heading', { level: 1 }).or(p.getByRole('heading', { level: 2 })).first()).toBeVisible()],
        ['7-late', '/late', (p) => expect(p.getByRole('heading', { level: 1 }).or(p.getByRole('heading', { level: 2 })).first()).toBeVisible()],
      ];
      const sideways: string[] = [];
      for (const [name, url, ready] of screens) {
        await page.goto(url);
        await ready(page);
        if (layout.fontPx > 0)
          expect(await page.evaluate(() => parseFloat(getComputedStyle(document.documentElement).fontSize))).toBe(layout.fontPx);
        if (name === '1-list' && layout.name === '375')
          await expect(page.getByText(/· \d+ days? overdue/).first()).toBeVisible();
        await settle(page);
        if (await page.evaluate(() => document.documentElement.scrollWidth > window.innerWidth)) sideways.push(name);
        await (layout.fontPx > 0 ? shootTall : shoot)(page, `${layout.name}-${scheme}-${name}`);
        if (layout.fontPx > 0)
          expect(await page.evaluate(() => parseFloat(getComputedStyle(document.documentElement).fontSize)), 'still 200 % after the shot').toBe(layout.fontPx);
      }
      expect(sideways, 'pages that scroll sideways').toEqual([]);
    });
  }
}
