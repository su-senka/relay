import { expect, type Page } from '@playwright/test';

/** Picks a person in one of the form's people pickers (search needs at least 2 characters). */
export async function pickPerson(page: Page, label: string, name: string) {
  const input = page.getByRole('combobox', { name: label });
  await input.click();
  await input.fill(name);
  await page.getByRole('option', { name, exact: true }).click();
  await page.keyboard.press('Escape');
}

/** Options a picker offers for a search: used to check exclusions between roles. */
export async function personOptions(page: Page, label: string, query: string) {
  const input = page.getByRole('combobox', { name: label });
  await input.click();
  await input.fill(query);
  const listbox = page.getByRole('listbox');
  await expect(listbox.or(page.getByText('Nobody found'))).toBeVisible();
  const options = await page.getByRole('option').allTextContents();
  await input.fill('');
  await page.keyboard.press('Escape');
  return options;
}

export async function pickSection(page: Page, name: string) {
  const input = page.getByRole('combobox', { name: 'Sections' });
  await input.click();
  await page.getByRole('option', { name }).click();
  await page.keyboard.press('Escape');
}

export async function setDate(page: Page, label: 'Start' | 'Deadline', isoDate: string) {
  await page.getByLabel(label).fill(isoDate);
}

export async function selectCategory(page: Page, name: string) {
  await page.getByRole('combobox', { name: 'Category' }).click();
  await page.getByRole('option', { name }).click();
}

export const submitButton = (page: Page, label: 'Create task') =>
  page.getByRole('button', { name: label });

/** The helper text under a field, i.e. the validation message a user reads. */
export const fieldMessage = (page: Page, text: string) => page.getByText(text, { exact: true });
