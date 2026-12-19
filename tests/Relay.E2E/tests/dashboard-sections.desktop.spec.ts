import { test, expect } from '@playwright/test';
import { storageStatePath } from '../lib/env';

/**
 * Section cards: every number links to the Tasks
 * segment it counts, filtered to the section, and the segment shows the same number.
 */
test.use({ storageState: storageStatePath('superAdmin') });

for (const [label, segment] of [
  ['Total', 'All'],
  ['Completed', 'Completed'],
  ['Overdue', 'Overdue'],
] as const) {
  test(`a card's ${label} number equals the ${segment} segment after the click`, async ({ page }) => {
    await page.goto('/dashboard');
    const link = page.getByRole('link', { name: new RegExp(`^${label}: \\d+ – `) }).first();
    await expect(link).toBeVisible();
    const [, count, section] = (await link.getAttribute('aria-label'))!.match(/: (\d+) – (.+)$/)!;

    await link.click();
    await expect(page).toHaveURL(/\/assignments\?ctr=\d+/);
    await expect(page.getByText(`Section: ${section}`)).toBeVisible();
    const radio = page.getByRole('radio', { name: new RegExp(`^${segment}\\s*${count}$`) });
    await expect(radio).toBeVisible();
    await expect(radio).toHaveAttribute('aria-checked', 'true');
  });
}
