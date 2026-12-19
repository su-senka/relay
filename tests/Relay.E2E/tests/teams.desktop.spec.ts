import { test, expect, type Page } from '@playwright/test';
import { api, apiStatus, createAssignment, detail } from '../lib/api';
import { RUN, DEPARTMENTS, USERS, YEAR, storageStatePath, type Role } from '../lib/env';

/**
 * "Teams": an admin of the department makes a team in Admin; its people
 * filter Tasks tasks by it and add it to Coworker in one step; nobody outside the department sees
 * it unless they are in it, and only its admins change it.
 */

interface TeamSummary { id: number; name: string; memberCount: number }

const four: Role[] = ['user', 'user2', 'departmentAdmin', 'otherDepartment'];

async function makeTeam(name: string, members: Role[] = four): Promise<number> {
  const created = await api<{ id: number }>('departmentAdmin', 'POST', '/teams', {
    departmentId: DEPARTMENTS.finance.id, name, description: null, memberGuids: members.map((r) => USERS[r].guid),
  });
  return created.id;
}

/** A person in the dialog's multi picker; no Escape, which would close the dialog. */
async function addMember(page: Page, name: string) {
  const input = page.getByRole('dialog').getByRole('combobox', { name: 'Members' });
  await input.fill(name);
  await page.getByRole('option', { name, exact: true }).click();
}

test.describe('as an admin of the department', () => {
  test.use({ storageState: storageStatePath('departmentAdmin') });

  test('makes a team of four in Admin, one of them from another department', async ({ page }) => {
    await page.goto('/admin?s=teams');
    await page.getByRole('button', { name: 'New team' }).click();
    const dialog = page.getByRole('dialog', { name: 'New team' });
    await dialog.getByRole('textbox', { name: 'Team name' }).fill(`Facilities ${RUN}`);
    for (const role of four) await addMember(page, USERS[role].name);
    await dialog.getByRole('button', { name: 'Create' }).click();

    await expect(page.getByText(`Team Facilities ${RUN} created.`)).toBeVisible();
    await expect(page.getByRole('button', { name: `Edit team Facilities ${RUN}` })).toContainText('4 members');
    const teams = await api<TeamSummary[]>('departmentAdmin', 'GET', `/teams?departmentId=${DEPARTMENTS.finance.id}`);
    expect(teams.find((g) => g.name === `Facilities ${RUN}`)?.memberCount).toBe(4);
  });
});

test.describe('as a member of the department', () => {
  test('filters Tasks by the team: tasks its members solve or work on', async ({ page }) => {
    const team = await makeTeam(`Filtr ${RUN}`);
    const theirs = await createAssignment('superAdmin', { name: `Team task ${RUN}`, solverGuids: [USERS.user2.guid] });
    await createAssignment('superAdmin', { name: `Mimo skupinu ${RUN}`, solverGuids: [USERS.superAdmin.guid] });

    await page.goto(`/assignments?q=${RUN}`);
    await expect(page.getByRole('link', { name: `Mimo skupinu ${RUN}` }).first()).toBeVisible();
    await page.getByRole('button', { name: /^Filtry/ }).click();
    await page.getByRole('combobox', { name: 'Team' }).click();
    await page.getByRole('option', { name: `Filtr ${RUN}` }).click();
    await page.getByRole('button', { name: 'Done' }).click();

    await expect(page).toHaveURL(new RegExp(`grp=${team}`));
    await expect(page.getByText(`Team: Filtr ${RUN}`)).toBeVisible();
    await expect(page.locator(`a[href="/assignments/${theirs}"]`).first()).toBeVisible();
    await expect(page.getByRole('link', { name: `Mimo skupinu ${RUN}` })).toHaveCount(0);
  });

  test('adds the whole team to Coworker in one step; the Solver stays Solver', async ({ page }) => {
    const name = `Helpers ${RUN}`;
    await makeTeam(name);
    // createAssignment makes `user` the Solver, and they are in the team.
    const task = await createAssignment('superAdmin', { name: `For the team ${RUN}` });

    await page.goto(`/assignments/${task}`);
    await page.getByRole('button', { name: 'Add coworker' }).click();
    await page.getByRole('button', { name: `Team ${name}, 4 members` }).click();

    await expect(page.getByText(`Coworker: 3 people added from team ${name}.`)).toBeVisible();
    const after = await detail('superAdmin', task);
    expect(after.coworkers.map((p) => p.guid).sort()).toEqual([USERS.user2.guid, USERS.departmentAdmin.guid, USERS.otherDepartment.guid].sort());
    expect(after.solverList.map((p) => p.guid)).toEqual([USERS.user.guid]);
  });

  test('sees the team’s page but may not change the team', async ({ page }) => {
    const team = await makeTeam(`Reading ${RUN}`);
    await page.goto(`/teams/${team}`);
    await expect(page.getByRole('heading', { level: 1, name: `Reading ${RUN}` })).toBeVisible();
    await expect(page.getByRole('list', { name: 'Members' }).getByRole('listitem')).toHaveCount(4);
    await expect(page.getByRole('button', { name: 'Edit' })).toHaveCount(0);

    const put = await apiStatus('user', 'PUT', `/teams/${team}`, { name: 'Renamed', description: null, memberGuids: null });
    expect(put.status).toBe(403);
    expect((await apiStatus('user', 'DELETE', `/teams/${team}`)).status).toBe(403);
  });
});

test.describe('outside the department', () => {
  test.use({ storageState: storageStatePath('otherDepartmentAdmin') });

  test('a person who is not in the team does not find it; one who is sees it', async ({ page }) => {
    const team = await makeTeam(`Foreign ${RUN}`);

    await page.goto(`/teams/${team}`);
    await expect(page.getByText('Team not found')).toBeVisible();
    expect((await apiStatus('otherDepartmentAdmin', 'GET', `/teams/${team}?year=${YEAR}`)).status).toBe(404);
    expect(await api<TeamSummary[]>('otherDepartmentAdmin', 'GET', `/teams?departmentId=${DEPARTMENTS.finance.id}`)).toEqual([]);
    // Filtering by it is not a way to learn who is in it.
    expect((await apiStatus('otherDepartmentAdmin', 'POST', '/assignments/list', {
      isGlobalSearch: false, departmentId: DEPARTMENTS.operations.id, year: YEAR, skip: 0, take: 10, name: '', tagIds: [], teamId: team,
    })).status).toBe(404);

    // The member from the other department sees the team they are in, and only that one of the department's.
    const theirs = await api<TeamSummary[]>('otherDepartment', 'GET', `/teams?departmentId=${DEPARTMENTS.finance.id}`);
    expect(theirs.map((g) => g.id)).toContain(team);
    expect((await apiStatus('otherDepartment', 'GET', `/teams/${team}?year=${YEAR}`)).status).toBe(200);
  });
});
