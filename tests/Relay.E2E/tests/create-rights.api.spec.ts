import { test, expect } from '@playwright/test';
import { api, apiStatus, createAssignment } from '../lib/api';
import { RUN, USERS } from '../lib/env';

/**
 * Who may create: app admins, and the admins and position holders of a department in
 * it, create anything; everyone else only sub-tasks under a task they are on. Seed: user01 (`user`) is
 * plain, user06 (`user2`) holds DCFO in Finance, user03 (`departmentAdmin`) administers it.
 *
 * Every task here starts today: only admins may backdate, and a backdated start is refused (400) before
 * the rights are checked.
 */
const day = (offset: number) => new Date(Date.now() + offset * 86_400_000).toISOString().slice(0, 10) + 'T00:00:00Z';
const dates = { year: new Date().getFullYear(), dateStarted: day(0), dateOfExpectedCompletion: day(30) };

const topLevel = (name: string) => ({
  percentFinished: 0,
  ...dates,
  description: '',
  categoryId: 1,
  sectionIds: [1],
  solverGuids: [USERS.user.guid],
  coworkersGuids: [],
  informedGuids: [],
  departmentIds: [2],
  tags: [],
  name,
});

test.describe('top-level task', () => {
  test('a plain user is refused, and told so before trying', async () => {
    expect((await apiStatus('user', 'POST', '/assignments', topLevel(`Top – user ${RUN}`))).status).toBe(403);
    expect(await api<{ canCreateTopLevel: boolean }>('user', 'GET', '/assignments/can-create')).toEqual({ canCreateTopLevel: false });
  });

  test('a position holder of the department creates one', async () => {
    expect(await api<{ canCreateTopLevel: boolean }>('user2', 'GET', '/assignments/can-create')).toEqual({ canCreateTopLevel: true });
    expect(await createAssignment('user2', { ...dates, name: `Top – position holder ${RUN}` })).toBeGreaterThan(0);
  });

  test('the admin of the department creates one', async () => {
    expect(await createAssignment('departmentAdmin', { ...dates, name: `Top – admin ${RUN}` })).toBeGreaterThan(0);
  });
});

test.describe('sub-task', () => {
  test('a plain user creates one under a task they are on, not under one they are not', async () => {
    const theirs = await createAssignment('superAdmin', { ...dates, name: `Parent with user ${RUN}`, solverGuids: [USERS.user.guid] });
    const others = await createAssignment('superAdmin', { ...dates, name: `Parent without user ${RUN}`, solverGuids: [USERS.user2.guid] });

    expect(await createAssignment('user', { ...dates, name: `Sub-task – mine ${RUN}`, parentId: theirs, solverGuids: [USERS.user.guid] })).toBeGreaterThan(0);
    const refused = await apiStatus('user', 'POST', '/assignments', {
      ...topLevel(`Sub-task – other ${RUN}`), parentId: others, responsibleGuid: null, solverGuids: [USERS.user.guid],
    });
    expect(refused.status).toBe(403);

    const [mine, notMine] = await Promise.all([
      api<{ canCreateSubAssignment: boolean }>('user', 'GET', `/assignments/detail/${theirs}`),
      api<{ canCreateSubAssignment: boolean }>('user', 'GET', `/assignments/detail/${others}`),
    ]);
    expect(mine.canCreateSubAssignment).toBe(true);
    expect(notMine.canCreateSubAssignment).toBe(false);
  });

  test('a position holder of the department creates one under any of its tasks, at any level', async () => {
    const root = await createAssignment('superAdmin', { ...dates, name: `Root ${RUN}`, solverGuids: [USERS.user.guid] });
    const child = await createAssignment('superAdmin', { ...dates, name: `Child ${RUN}`, parentId: root, solverGuids: [USERS.user.guid] });
    expect(await createAssignment('user2', { ...dates, name: `Grandchild – position holder ${RUN}`, parentId: child, solverGuids: [USERS.user.guid] })).toBeGreaterThan(0);
  });
});
