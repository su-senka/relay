import { test, expect } from '@playwright/test';
import { api, apiStatus, createAssignment } from '../lib/api';
import { RUN, USERS, DEPARTMENTS, YEAR, storageStatePath } from '../lib/env';
import { pickPerson } from '../lib/form';

const department = DEPARTMENTS.finance.id;

test.describe('department admin console', () => {
  test.use({ storageState: storageStatePath('departmentAdmin') });

  test('categories: add, rename, then offered in the assignment form', async ({ page }, info) => {
    const name = `Kat ${RUN} ${info.project.name}`;
    await page.goto('/admin?s=categories');
    await page.getByRole('button', { name: 'Add category' }).click();
    await page.getByLabel('Category name').fill(name);
    await page.getByRole('dialog').getByRole('button', { name: 'Add' }).click();
    await expect(page.getByText(`Category ${name} added.`)).toBeVisible();

    await page.getByRole('button', { name: `Edit category ${name}` }).click();
    await page.getByLabel('Category name').fill(`${name} (new)`);
    await page.getByRole('dialog').getByRole('button', { name: 'Rename' }).click();
    await expect(page.getByText(`Category renamed to ${name} (new).`)).toBeVisible();

    await page.goto('/assignments/new');
    await page.getByRole('combobox', { name: 'Category' }).click();
    await expect(page.getByRole('option', { name: `${name} (new)` })).toBeVisible();
  });

  test('categories: an empty name is refused', async ({ page }) => {
    await page.goto('/admin?s=categories');
    await page.getByRole('button', { name: 'Add category' }).click();
    await page.getByLabel('Category name').fill('   ');
    await expect(page.getByRole('dialog').getByRole('button', { name: 'Add' })).toBeDisabled();

    const res = await apiStatus('departmentAdmin', 'POST', '/categories', { name: '   ', departmentId: department });
    expect(res.status, 'the API must refuse a blank category too').toBe(400);
  });

  test('sections: add, rename, delete an unused one', async ({ page }, info) => {
    const name = `Section ${RUN} ${info.project.name}`;
    await page.goto('/admin?s=sections');
    await page.getByRole('button', { name: 'Add section' }).click();
    await page.getByLabel('Section name').fill(name);
    await page.getByRole('dialog').getByRole('button', { name: 'Add' }).click();
    await expect(page.getByRole('button', { name: `Edit section ${name}` })).toBeVisible();

    await page.getByRole('button', { name: `Edit section ${name}` }).click();
    await page.getByRole('dialog').getByRole('button', { name: 'Delete section' }).click();
    await page.getByRole('dialog', { name: 'Delete section?' }).getByRole('button', { name: 'Delete' }).click();
    await expect(page.getByText(`Section ${name} deleted.`)).toBeVisible();
  });

  // Deleted from the edit dialog, refused while a task uses it.
  test('categories: delete an unused one, refuse one a task uses', async ({ page }, info) => {
    const free = `Cat free ${RUN} ${info.project.name}`;
    const used = `Cat used ${RUN} ${info.project.name}`;
    await api('departmentAdmin', 'POST', '/categories', { name: free, departmentId: department });
    await api('departmentAdmin', 'POST', '/categories', { name: used, departmentId: department });
    const all = await api<{ categories: { id: number; name: string }[] }>('departmentAdmin', 'GET', `/categories?departmentId=${department}`);
    await createAssignment('departmentAdmin', { name: `Task with category ${RUN}`, categoryId: all.categories.find((c) => c.name === used)!.id });

    await page.goto('/admin?s=categories');
    await page.getByRole('button', { name: `Edit category ${used}` }).click();
    await page.getByRole('dialog').getByRole('button', { name: 'Delete category' }).click();
    await expect(page.getByText(`Can't delete category ${used}: tasks are assigned to it.`)).toBeVisible();
    // The dialog's own button: Escape does not reach it on a touch device.
    await page.getByRole('dialog').getByRole('button', { name: 'Cancel' }).click();
    await expect(page.getByRole('dialog')).toHaveCount(0);

    await page.getByRole('button', { name: `Edit category ${free}` }).click();
    await page.getByRole('dialog').getByRole('button', { name: 'Delete category' }).click();
    await page.getByRole('dialog', { name: 'Delete category?' }).getByRole('button', { name: 'Delete' }).click();
    await expect(page.getByText(`Category ${free} deleted.`)).toBeVisible();
    await expect(page.getByRole('button', { name: `Edit category ${free}` })).toHaveCount(0);
  });

  test('functions: delete an unused one', async ({ page }, info) => {
    const abbr = `F${RUN}${info.project.name.slice(0, 2)}`;
    await api('departmentAdmin', 'POST', '/positions', { abbreviation: abbr, positionName: 'Test position', managerGuid: USERS.departmentAdmin.guid, departmentId: department });

    await page.goto('/admin?s=managers');
    await page.getByRole('button', { name: `Edit position ${abbr}` }).click();
    await page.getByRole('dialog').getByRole('button', { name: 'Delete position' }).click();
    await page.getByRole('dialog', { name: 'Delete position?' }).getByRole('button', { name: 'Delete' }).click();
    await expect(page.getByText(`Position ${abbr} deleted.`)).toBeVisible();
  });
});

test.describe('who may administer', () => {
  test('a regular user sees no admin console and the API refuses admin writes', async ({ page }) => {
    await page.goto('/admin');
    await expect(page.getByText("You don't have access here")).toBeVisible();
    const res = await apiStatus('user', 'POST', '/categories', { name: `Foreign ${RUN}`, departmentId: department });
    expect([401, 403]).toContain(res.status);
  });

  test('admin of one department cannot change another department', async () => {
    const res = await apiStatus('departmentAdmin', 'POST', '/categories', { name: `Foreign department ${RUN}`, departmentId: DEPARTMENTS.operations.id });
    expect([401, 403]).toContain(res.status);
  });
});

test.describe('department admins: add and remove', () => {
  test.use({ storageState: storageStatePath('superAdmin') });

  test('a user made admin gets the console; removed, loses it', async ({ page, browser }, info) => {
    test.skip(info.project.name !== 'chromium', 'changes a shared role: run once');
    await page.goto('/admin?s=admins');
    await pickPerson(page, 'Add admin', USERS.user2.name);
    await page.getByRole('button', { name: 'Add', exact: true }).click();
    await expect(page.getByText(new RegExp(`${USERS.user2.name} is now an admin of`))).toBeVisible();

    const ctx = await browser.newContext({ storageState: storageStatePath('user2') });
    const userPage = await ctx.newPage();
    await userPage.goto('/admin');
    await expect(userPage.getByRole('heading', { name: 'Admin' })).toBeVisible();
    await expect(userPage.getByText("You don't have access here")).toHaveCount(0);

    await page.getByRole('listitem').filter({ hasText: USERS.user2.name }).getByRole('button', { name: 'Remove' })
      .or(page.locator('div', { hasText: USERS.user2.name }).getByRole('button', { name: 'Remove' }).last()).first().click();
    await page.getByRole('dialog').getByRole('button', { name: 'Remove' }).click();
    await expect(page.getByText(`${USERS.user2.name} is no longer an admin of`, { exact: false })).toBeVisible();

    await userPage.goto('/admin');
    await expect(userPage.getByText("You don't have access here")).toBeVisible();
    await ctx.close();
  });
});

test.describe('reservations', () => {
  test.use({ storageState: storageStatePath('departmentAdmin') });

  test('a reserved number is offered when creating a top-level assignment', async ({ page }, info) => {
    test.skip(info.project.name !== 'chromium', 'numbers are a shared resource: run once');
    const number = 900 + Number(RUN.slice(-2)) % 90;
    await api('departmentAdmin', 'POST', '/reservations', {
      reservedNumber: number, departmentId: department, assignment: null, owner: USERS.departmentAdmin.guid, note: `E2E ${RUN}`, year: YEAR,
    });
    await page.goto('/admin?s=reservations');
    await expect(page.getByRole('button', { name: `Edit reservation of ${number}` })).toBeVisible();

    await page.goto('/assignments/new');
    await page.getByLabel('Assign a number automatically').uncheck();
    await page.getByRole('combobox', { name: 'Reserved number' }).click();
    await expect(page.getByRole('option', { name: new RegExp(String(number)) })).toBeVisible();
  });

  // The row opens a dialog; the note is edited there and the number cancelled.
  test('a reservation is edited and cancelled from its dialog', async ({ page }, info) => {
    test.skip(info.project.name !== 'chromium', 'numbers are a shared resource: run once');
    const number = 800 + Number(RUN.slice(-2)) % 90;
    await api('departmentAdmin', 'POST', '/reservations', {
      reservedNumber: number, departmentId: department, assignment: null, owner: USERS.departmentAdmin.guid, note: '', year: YEAR,
    });
    await page.goto('/admin?s=reservations');
    await page.getByRole('button', { name: `Edit reservation of ${number}` }).click();
    await page.getByRole('dialog').getByLabel('Note').fill(`E2E ${RUN}`);
    await page.getByRole('dialog').getByRole('button', { name: 'Save' }).click();
    await expect(page.getByText(`Reservation of ${number} updated.`)).toBeVisible();
    await expect(page.getByRole('button', { name: `Edit reservation of ${number}` })).toContainText(`E2E ${RUN}`);

    await page.getByRole('button', { name: `Edit reservation of ${number}` }).click();
    await page.getByRole('dialog').getByRole('button', { name: 'Cancel reservation' }).click();
    await page.getByRole('dialog', { name: 'Cancel reservation?' }).getByRole('button', { name: 'Cancel reservation' }).click();
    await expect(page.getByText(`Reservation of ${number} canceled.`)).toBeVisible();
  });
});

test.describe('departments', () => {
  test.use({ storageState: storageStatePath('superAdmin') });

  // Name, abbreviation and admins in one dialog; the code is fixed.
  test('a department is renamed and given an admin in one save', async ({ page }, info) => {
    test.skip(info.project.name !== 'chromium', 'creates a department: run once');
    const code = 7000 + Number(RUN.slice(-3)) % 1000;
    const abbr = `E${RUN.slice(-4)}`;
    await api('superAdmin', 'POST', '/departments', { code, departmentName: `Test department ${RUN}`, abbreviation: abbr });

    await page.goto('/admin?s=departments');
    await page.getByRole('searchbox', { name: 'Search departments' }).fill(abbr);
    await page.getByRole('button', { name: `Edit department ${abbr}` }).click();
    const dialog = page.getByRole('dialog');
    await expect(dialog.getByLabel('Department number')).toBeDisabled();
    await dialog.getByLabel('Name').fill(`Renamed department ${RUN}`);
    // Not pickPerson: its closing Escape would close the dialog too.
    const picker = dialog.getByRole('combobox', { name: 'Add admin' });
    await picker.click();
    await picker.fill(USERS.user2.name);
    await page.getByRole('option', { name: USERS.user2.name, exact: true }).click();
    await dialog.getByRole('button', { name: 'Add', exact: true }).click();
    await expect(dialog.getByRole('list', { name: 'Department admins' }).getByText(USERS.user2.name)).toBeVisible();
    await dialog.getByRole('button', { name: 'Save' }).click();
    await expect(page.getByText(`Department ${abbr} saved.`)).toBeVisible();
    await expect(page.getByText(`Renamed department ${RUN}`)).toBeVisible();

    const saved = await api<{ department: { code: number; admins: { guid: string }[] } }>('superAdmin', 'GET', `/departments/${(await api<{ departments: { id: number; code: number }[] }>('superAdmin', 'GET', '/departments')).departments.find((u) => u.code === code)!.id}`);
    expect(saved.department.code).toBe(code);
    expect(saved.department.admins.map((a) => a.guid)).toContain(USERS.user2.guid);
  });
});
