import { test, expect } from '@playwright/test';
import { api, apiStatus, createAssignment, detail, patchStatus, type CreateInput } from '../lib/api';
import { RUN, USERS, YEAR } from '../lib/env';

/** Builds a create body the way createAssignment does, for calls that are expected to fail. */
function createBody(input: Partial<CreateInput> & Record<string, unknown>) {
  return {
    percentFinished: 0, year: YEAR, level: input.parentId ? 1 : 0,
    dateStarted: `${YEAR}-10-01T00:00:00Z`, dateOfExpectedCompletion: `${YEAR}-12-31T00:00:00Z`,
    description: '', categoryId: 1, sectionIds: [1], responsibleGuid: USERS.superAdmin.guid,
    solverGuids: [USERS.user.guid], coworkersGuids: [], informedGuids: [], departmentIds: [2], tags: [],
    name: `Validace ${RUN}`,
    ...input,
  };
}

const errorsOf = (body: unknown) =>
  Object.values((body as { errors?: Record<string, string[]> }).errors ?? {}).flat().join(' | ');

async function expectRejected(method: 'POST', body: unknown, message: string | RegExp) {
  return expectRefused(await apiStatus('superAdmin', method, '/assignments', body), message);
}

function expectRefused(res: { status: number; body: unknown }, message: string | RegExp) {
  expect(res.status, JSON.stringify(res.body).slice(0, 300)).toBe(400);
  expect(errorsOf(res.body)).toMatch(message);
}

test.describe('create: the API refuses what the form refuses', () => {
  const cases: [string, Record<string, unknown>, string | RegExp][] = [
    ['empty name', { name: '' }, 'Fill in the task name.'],
    ['whitespace name', { name: '   ' }, 'Fill in the task name.'],
    ['name over 1000 chars', { name: 'x'.repeat(1001) }, 'at most 1000 characters'],
    ['no solver', { solverGuids: [] }, 'Pick a solver.'],
    ['two solvers', { solverGuids: [USERS.user.guid, USERS.user2.guid] }, 'Pick one solver.'],
    ['no section', { sectionIds: [] }, 'Pick at least one section.'],
    ['no due date', { dateOfExpectedCompletion: '0001-01-01T00:00:00' }, 'Fill in the deadline.'],
    ['due before start', { dateStarted: `${YEAR}-11-10T00:00:00Z`, dateOfExpectedCompletion: `${YEAR}-11-09T00:00:00Z` }, "The deadline can't be before the start."],
    ['percent over 100', { percentFinished: 101 }, 'mezi 0 a 100'],
    ['percent negative', { percentFinished: -1 }, 'mezi 0 a 100'],
    ['solver also coworker', { coworkersGuids: [USERS.user.guid] }, 'only one role on a task'],
    ['solver also informed', { informedGuids: [USERS.user.guid] }, 'only one role on a task'],
    ['coworker also informed', { coworkersGuids: [USERS.user2.guid], informedGuids: [USERS.user2.guid] }, 'only one role on a task'],
    ['malformed person id', { solverGuids: ['not-a-guid'] }, 'Invalid person id.'],
  ];

  for (const [name, input, message] of cases)
    test(name, async () => expectRejected('POST', createBody(input), message));

  test('owner may also be a solver', async () => {
    const id = await createAssignment('superAdmin', {
      name: `Responsible solver ${RUN}`, responsibleGuid: USERS.user.guid, solverGuids: [USERS.user.guid],
    });
    expect((await detail('superAdmin', id)).solverList.map((s) => s.guid)).toContain(USERS.user.guid);
  });

  test('due date equal to start date is valid', async () => {
    const id = await createAssignment('superAdmin', {
      name: `Same day ${RUN}`, dateStarted: `${YEAR}-11-10T00:00:00Z`, dateOfExpectedCompletion: `${YEAR}-11-10T00:00:00Z`,
    });
    expect(id).toBeGreaterThan(0);
  });

  test('regular user cannot backdate the start', async () => {
    const res = await apiStatus('user', 'POST', '/assignments', createBody({
      // Two days ago: always in the past, whatever the date (no backdating is allowed at all).
      responsibleGuid: USERS.user.guid, dateStarted: new Date(Date.now() - 2 * 86_400_000).toISOString().slice(0, 10) + 'T00:00:00Z',
    }));
    expect(res.status).toBe(400);
    expect(errorsOf(res.body)).toMatch("can't be before");
  });

  test.describe('sub-assignment inside its parent dates', () => {
    let parent: number;
    test.beforeAll(async () => {
      parent = await createAssignment('superAdmin', {
        name: `Parent dates ${RUN}`, dateStarted: `${YEAR}-10-10T00:00:00Z`, dateOfExpectedCompletion: `${YEAR}-11-30T00:00:00Z`,
      });
    });

    test('due after parent due is refused', async () =>
      expectRejected('POST', createBody({ parentId: parent, responsibleGuid: null, dateStarted: `${YEAR}-10-10T00:00:00Z`, dateOfExpectedCompletion: `${YEAR}-12-01T00:00:00Z` }),
        `The deadline can't be after the parent task's deadline (30.11.${YEAR}).`));

    test('start before parent start is refused', async () =>
      expectRejected('POST', createBody({ parentId: parent, responsibleGuid: null, dateStarted: `${YEAR}-10-09T00:00:00Z`, dateOfExpectedCompletion: `${YEAR}-11-01T00:00:00Z` }),
        `The start can't be before the parent task's start (10.10.${YEAR}).`));

    test('exactly the parent range is valid', async () => {
      const id = await createAssignment('superAdmin', {
        name: `Child bounds ${RUN}`, parentId: parent, dateStarted: `${YEAR}-10-10T00:00:00Z`, dateOfExpectedCompletion: `${YEAR}-11-30T00:00:00Z`,
      });
      expect(id).toBeGreaterThan(0);
    });

    test('non-existent parent is refused', async () =>
      expectRejected('POST', createBody({ parentId: 99_999_999, responsibleGuid: null }), "The parent task doesn't exist."));
  });
});

// Editing is inline: each field on its own, people one at a time.
test.describe('edit: the API refuses what the form refuses', () => {
  let id: number;
  test.beforeAll(async () => {
    id = await createAssignment('superAdmin', { name: `Edit validation ${RUN}` });
  });

  const cases: [string, Record<string, unknown>, string | RegExp][] = [
    ['empty name', { name: ' ' }, 'Fill in the task name.'],
    ['due before start', { dateStarted: `${YEAR}-11-10T00:00:00Z`, dateOfExpectedCompletion: `${YEAR}-11-01T00:00:00Z` }, "The deadline can't be before the start."],
    ['percent over 100', { percentFinished: 150 }, 'mezi 0 a 100'],
    ['unknown state', { state: 7 }, 'The state only switches between Ongoing and Canceled'],
  ];

  for (const [name, changes, message] of cases)
    test(name, async () => expectRefused(await patchStatus('superAdmin', id, changes), message));

  test('the last solver can be replaced, not removed', async () =>
    expectRefused(await apiStatus('superAdmin', 'DELETE', `/assignments/${id}/people/${USERS.user.guid}?role=2`), 'Pick a solver.'));

  test('the last section stays', async () => {
    const section = (await detail('superAdmin', id)).sections[0];
    expectRefused(await apiStatus('superAdmin', 'DELETE', `/assignments/${id}/sections/${section.id}`), 'Pick at least one section.');
  });

  test('the solver cannot also be informed', async () =>
    expectRefused(
      await apiStatus('superAdmin', 'POST', `/assignments/${id}/people`, { guid: USERS.user.guid, role: 4 }),
      'only one role on a task',
    ));

  test('a field changed meanwhile is a 409 with its value now', async () => {
    const d = await detail('superAdmin', id);
    await api('superAdmin', 'PATCH', `/assignments/${id}`, { percentFinished: { from: d.percentFinished, to: 35 } });
    const res = await apiStatus('superAdmin', 'PATCH', `/assignments/${id}`, { percentFinished: { from: d.percentFinished, to: 45 } });
    expect(res.status).toBe(409);
    expect(res.body).toMatchObject({ errorCode: 'ASSIGNMENT_FIELD_CONFLICT', current: { percentFinished: 35 } });
  });

  test.describe('parent dates must still contain the children', () => {
    let parent: number;
    test.beforeAll(async () => {
      parent = await createAssignment('superAdmin', {
        name: `Parent edit ${RUN}`, dateStarted: `${YEAR}-10-01T00:00:00Z`, dateOfExpectedCompletion: `${YEAR}-12-31T00:00:00Z`,
      });
      await createAssignment('superAdmin', {
        name: `Child A ${RUN}`, parentId: parent, dateStarted: `${YEAR}-10-05T00:00:00Z`, dateOfExpectedCompletion: `${YEAR}-11-20T00:00:00Z`,
      });
      await createAssignment('superAdmin', {
        name: `Child B ${RUN}`, parentId: parent, dateStarted: `${YEAR}-10-15T00:00:00Z`, dateOfExpectedCompletion: `${YEAR}-12-15T00:00:00Z`,
      });
    });

    test('parent due moved before the latest child due is refused', async () =>
      expectRefused(await patchStatus('superAdmin', parent, { dateOfExpectedCompletion: `${YEAR}-12-14T00:00:00Z` }),
        new RegExp(`The deadline can't be before sub-task .*'s deadline \\(15 Dec ${YEAR}\\)\\.`)));

    test('parent start moved after the earliest child start is refused', async () =>
      expectRefused(await patchStatus('superAdmin', parent, { dateStarted: `${YEAR}-10-06T00:00:00Z` }),
        new RegExp(`The start can't be after sub-task .*'s start \\(5 Oct ${YEAR}\\)\\.`)));

    test('parent range shrunk exactly to its children is valid', async () => {
      const res = await patchStatus('superAdmin', parent, {
        dateStarted: `${YEAR}-10-05T00:00:00Z`, dateOfExpectedCompletion: `${YEAR}-12-15T00:00:00Z`,
      });
      expect(res.status).toBe(200);
    });
  });

  test('requesting "Completed" through edit does not complete the assignment', async () => {
    const target = await createAssignment('superAdmin', { name: `Bez kontroly ${RUN}` });
    expectRefused(await patchStatus('superAdmin', target, { state: 1 }), 'The state only switches between Ongoing and Canceled');
    expect((await detail('superAdmin', target)).state).not.toBe(1);
  });
});
