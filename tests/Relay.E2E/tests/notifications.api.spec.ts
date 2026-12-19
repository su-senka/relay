import { test, expect } from '@playwright/test';
import { api, createAssignment, detail, editAssignment, review, uploadAttachment } from '../lib/api';
import { NEXT, RUN, USERS, DEPARTMENTS, YEAR } from '../lib/env';
import { jobState, runDueDateJobNow } from '../lib/jobs';
import { expectNoMail, readable, waitForMail } from '../lib/mailpit';
import { addWorkingDays, daysBetween, isWorkingDay, calendarToday } from '../lib/workdays';

const person = (role: keyof typeof USERS) => ({ guid: USERS[role].guid, displayName: USERS[role].name });
const subjectOf = async (id: number, suffix: string) => `Relay task ${(await detail('superAdmin', id)).code} - ${suffix}`;

async function inbox(role: keyof typeof USERS) {
  return api<{ items: { message: string; assignmentId: number | null }[] }>(role, 'GET', '/notifications');
}

type BellItem = { id: number; message: string; assignmentId: number | null; createdAt: string };

/**
 * Every bell item of one task, read or not. The inbox holds only the newest 100 unread, and the
 * shared test users collect notices from every parallel spec, so an early one can fall out of it.
 */
async function bellFor(role: keyof typeof USERS, assignmentId: number) {
  const found: string[] = [];
  let cursor = '';
  for (let page = 0; page < 100; page++) {
    const { items, hasMore } = await api<{ items: BellItem[]; hasMore: boolean }>(role, 'GET', `/notifications/history?take=50${cursor}`);
    found.push(...items.filter((i) => i.assignmentId === assignmentId).map((i) => i.message));
    if (!hasMore || items.length === 0) break;
    const last = items[items.length - 1];
    cursor = `&beforeCreatedAt=${encodeURIComponent(last.createdAt)}&beforeId=${last.id}`;
  }
  return found;
}

test.describe.configure({ mode: 'serial' });

test.describe('mail for every assignment event', () => {
  let main: number;
  let mainCode: string;

  test('created: everyone involved and the department admins, no empty sections', async () => {
    main = await createAssignment('superAdmin', {
      name: `Notices ${RUN}`, description: '<p>Task <b>text</b></p>',
      responsibleGuid: USERS.superAdmin.guid,
      solverGuids: [USERS.user.guid], coworkersGuids: [USERS.user2.guid], informedGuids: [],
      dateStarted: `${YEAR}-10-01T00:00:00Z`, dateOfExpectedCompletion: `${NEXT}-03-31T00:00:00Z`,
    });
    mainCode = (await detail('superAdmin', main)).code;
    expect(mainCode).toMatch(/^\d{4} 26 \d{3}$/);

    const mail = await waitForMail(`${mainCode} - Top-level task created`, USERS.user.mail);
    expect(mail.Subject).toBe(`Relay task ${mainCode} - Top-level task created`);
    const text = readable(mail);
    expect(text).toContain(`Notices ${RUN}`);
    expect(text).toContain(`Author: ${USERS.superAdmin.name}`);
    expect(text).toContain('Coworker Demo User 06');
    expect(text).toContain('Description Task text');
    expect(text, 'empty "Informed" section').not.toContain('Informed');

    for (const role of ['user2', 'departmentAdmin'] as const)
      await waitForMail(`${mainCode} - Top-level task created`, USERS[role].mail);
  });

  test('edited: change table with real values and the note, not to the actor', async () => {
    await editAssignment('superAdmin', main, {
      name: `Notices ${RUN} (edited)`, percentFinished: 30,
      dateOfExpectedCompletion: `${NEXT}-02-28T00:00:00Z`,
      note: '<p>Reason <b>for it</b></p>',
    });
    const text = readable(await waitForMail(`${mainCode} - Changed`, USERS.user.mail));
    expect(text).toContain(`${USERS.superAdmin.name} changed task ${mainCode}`);
    expect(text).toContain('Change note Reason for it');
    expect(text).toContain(`Name Notices ${RUN} Notices ${RUN} (edited)`);
    expect(text).toContain('Progress 0 % 30 %');
    expect(text).toContain(`Deadline 31 Mar ${NEXT} 28 Feb ${NEXT}`);
    expect(text, 'unchanged start date must not be listed').not.toContain('Started');
    await expectNoMail(`${mainCode} - Changed`, USERS.superAdmin.mail, 5_000);
  });

  // People are added and removed without a note since inline editing.
  test('person added and removed: personal mail with author', async () => {
    await editAssignment('superAdmin', main, { newInformed: [person('otherDepartment')] });
    const added = readable(await waitForMail(`${mainCode} - Added to task`, USERS.otherDepartment.mail));
    expect(added).toContain(`You were added as Informed on task ${mainCode}`);
    expect(added).toContain(`Changed by: ${USERS.superAdmin.name}`);
    expect(added).not.toContain('Note');

    await editAssignment('superAdmin', main, { newInformed: [] });
    const removed = readable(await waitForMail(`${mainCode} - Removed from task`, USERS.otherDepartment.mail));
    expect(removed).toContain(`You were removed as Informed from task ${mainCode}`);
    expect(removed).toContain(`Changed by: ${USERS.superAdmin.name}`);
    expect(removed).not.toContain('Note');
  });

  test('comment: to the others, with the text', async () => {
    await api('user2', 'POST', '/comments', { assignmentId: main, text: '<p>Comment &lt;b&gt;</p>', authorGuid: USERS.user2.guid });
    const text = readable(await waitForMail(`${mainCode} - New comment`, USERS.user.mail));
    expect(text).toContain(`Author: ${USERS.user2.name}`);
    expect(text).toContain('Comment <b>');
    await expectNoMail(`${mainCode} - New comment`, USERS.user2.mail, 5_000);
  });

  test('attachment: name, author and a real date', async () => {
    await uploadAttachment('superAdmin', main, `attachment-${RUN}.txt`);
    const text = readable(await waitForMail(`${mainCode} - New attachment`, USERS.user.mail));
    expect(text).toContain(`Attachment: attachment-${RUN}.txt`);
    expect(text).toContain(`Added by: ${USERS.superAdmin.name}`);
    expect(text).not.toContain('1.1.0001');
  });

  test('review: submitted, returned and approved, each with its note; parent hears of completion', async () => {
    const sub = await createAssignment('superAdmin', {
      name: `Review ${RUN}`, parentId: main, solverGuids: [USERS.user2.guid],
      dateStarted: `${YEAR}-10-01T00:00:00Z`, dateOfExpectedCompletion: `${NEXT}-01-31T00:00:00Z`,
    });
    const subCode = (await detail('superAdmin', sub)).code;
    expect(subCode).toBe(`${mainCode} 001`);
    await waitForMail(`${subCode} - Sub-task created`, USERS.user2.mail);
    // Department admins hear about new top-level assignments only, not every sub-task.
    await expectNoMail(`${subCode} - Sub-task created`, USERS.departmentAdmin.mail, 5_000);

    await editAssignment('superAdmin', sub, { percentFinished: 100 });
    await review('user2', sub, 0, '<p>Done, please review.</p>');
    const submitted = readable(await waitForMail(`${subCode} - Submitted for review`, USERS.superAdmin.mail));
    expect(submitted).toContain(`${USERS.user2.name} marked the task done`);
    expect(submitted).toContain('Note Done, please review.');

    await review('superAdmin', sub, 2, '<p>Please add the attachment.</p>');
    const returned = readable(await waitForMail(`${subCode} - Sent back for rework`, USERS.user2.mail));
    expect(returned).toContain('Note Please add the attachment.');

    await review('user2', sub, 0);
    await review('superAdmin', sub, 1, '<p>Approved.</p>');
    const done = readable(await waitForMail(`${subCode} - Task completed`, USERS.user2.mail));
    expect(done).toContain(`Changed by: ${USERS.superAdmin.name}`);
    expect(done).toContain('Note Approved.');

    const parent = readable(await waitForMail(`${mainCode} - Sub-task completed`, USERS.user.mail));
    expect(parent).toContain(`Sub-task completed: ${subCode}`);
  });

  test('shared and unshared: the other department\'s admins', async () => {
    for (const action of [0, 1]) {
      const d = await detail('superAdmin', main);
      await api('superAdmin', 'POST', '/assignments/sharing', { assignmentId: main, departmentId: DEPARTMENTS.operations.id, action, rowVersion: d.rowVersion });
    }
    const shared = readable(await waitForMail(`${mainCode} - Shared with ${DEPARTMENTS.operations.name}`, USERS.otherDepartmentAdmin.mail));
    expect(shared).toContain(`The task was shared with ${DEPARTMENTS.operations.name}`);
    await waitForMail(`${mainCode} - No longer shared with ${DEPARTMENTS.operations.name}`, USERS.otherDepartmentAdmin.mail);
  });

  test('in-app: the same events reach the bell', async () => {
    const items = await bellFor('user', main);
    expect(items).toEqual(expect.arrayContaining([
      expect.stringContaining('Top-level task created'),
      expect.stringContaining('Change'),
      expect.stringContaining('New comment'),
      expect.stringContaining('New attachment'),
    ]));
  });
});

// Working days, the subject like other notices. The job matches deadlines up to
// n working days ahead, so the deadlines here are working days too; on a day off the job sends nothing.
test.describe('due-date reminder', () => {
  test('1 and 3 working days ahead, with the working days left', async () => {
    const today = calendarToday();
    test.skip(!isWorkingDay(today), `${today} is not a working day: the job sends no reminders`);
    const one = addWorkingDays(today, 1);
    const three = addWorkingDays(today, 3);

    const create = (name: string, deadline: string) => createAssignment('superAdmin', {
      name: `${name} ${RUN}`, dateStarted: `${today}T00:00:00Z`, dateOfExpectedCompletion: `${deadline}T00:00:00Z`,
      solverGuids: [USERS.user.guid],
    });
    const oneCode = (await detail('superAdmin', await create('In 1 working day', one))).code;
    const threeCode = (await detail('superAdmin', await create('In 3 working days', three))).code;

    const job = runDueDateJobNow();
    await expect.poll(() => jobState(job), { timeout: 60_000 }).toBe('Succeeded');

    const first = readable(await waitForMail(`${oneCode} - Deadline approaching`, USERS.user.mail));
    expect(first).toContain(daysBetween(today, one) === 1
      ? `Task due tomorrow: ${oneCode}`
      : '1 working day left');
    const third = readable(await waitForMail(`${threeCode} - Deadline approaching`, USERS.user.mail));
    expect(third).toContain('3 working days left');
  });
});

test.describe('per-user notification switches', () => {
  let id: number;
  let code: string;
  test.beforeAll(async () => {
    id = await createAssignment('superAdmin', {
      name: `Switches ${RUN}`, solverGuids: [USERS.user.guid], coworkersGuids: [USERS.user2.guid],
    });
    code = (await detail('superAdmin', id)).code;
    // user mutes everything; user2 keeps the defaults and is the control.
    await api('user', 'PUT', `/notification-settings/${id}`, { settings: 0 });
  });

  test('muted edits: no "Changed" mail or in-app notice, the control still gets them', async () => {
    await editAssignment('superAdmin', id, { percentFinished: 10 });
    await waitForMail(`${code} - Changed`, USERS.user2.mail);
    await expectNoMail(`${code} - Changed`, USERS.user.mail, 5_000);
    expect((await inbox('user')).items.filter((i) => i.assignmentId === id && i.message.includes('Change'))).toHaveLength(0);
  });

  test('muted comments: no mail, the control still gets it', async () => {
    await api('superAdmin', 'POST', '/comments', { assignmentId: id, text: 'Muted?', authorGuid: USERS.superAdmin.guid });
    await waitForMail(`${code} - New comment`, USERS.user2.mail);
    await expectNoMail(`${code} - New comment`, USERS.user.mail, 5_000);
  });

  test('muted attachments: no mail, the control still gets it', async () => {
    await uploadAttachment('superAdmin', id, `muted-${RUN}.txt`);
    await waitForMail(`${code} - New attachment`, USERS.user2.mail);
    await expectNoMail(`${code} - New attachment`, USERS.user.mail, 5_000);
  });

  test('switching back on restores the mail', async () => {
    await api('user', 'PUT', `/notification-settings/${id}`, { settings: 7 });
    await editAssignment('superAdmin', id, { percentFinished: 20 });
    await expect.poll(async () => {
      const res = await fetch(`http://localhost:8125/api/v1/search?query=${encodeURIComponent(`subject:"${code} - Changed" to:${USERS.user.mail}`)}`);
      return ((await res.json()) as { messages: unknown[] }).messages.length;
    }, { timeout: 60_000 }).toBeGreaterThan(0);
  });
});
