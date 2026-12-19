import { test, expect } from '@playwright/test';
import { api, createAssignment, detail } from '../lib/api';
import { RUN } from '../lib/env';

test.describe('number and tree-position allocation', () => {
  test('ten top-level assignments created at once all succeed with distinct codes', async () => {
    const ids = await Promise.all(
      Array.from({ length: 10 }, (_, i) => createAssignment('superAdmin', { name: `Race ${RUN} ${i}` })),
    );
    const codes = await Promise.all(ids.map(async (id) => (await detail('superAdmin', id)).code));
    expect(new Set(codes).size).toBe(10);
  });

  test('ten sub-assignments created at once under one parent all succeed with distinct codes', async () => {
    const parent = await createAssignment('superAdmin', { name: `Race parent ${RUN}` });
    const ids = await Promise.all(
      Array.from({ length: 10 }, (_, i) => createAssignment('superAdmin', { name: `Race child ${RUN} ${i}`, parentId: parent })),
    );
    const codes = await Promise.all(ids.map(async (id) => (await detail('superAdmin', id)).code));
    expect(new Set(codes).size).toBe(10);
  });

  test('deleting a middle sub-assignment does not make the next one reuse a live number', async () => {
    const parent = await createAssignment('superAdmin', { name: `Delete ${RUN}` });
    const children = [];
    for (let i = 1; i <= 3; i++)
      children.push(await createAssignment('superAdmin', { name: `Delete child ${RUN} ${i}`, parentId: parent }));

    await api('superAdmin', 'DELETE', `/assignments/${children[1]}`);
    const next = await createAssignment('superAdmin', { name: `Delete new ${RUN}`, parentId: parent });

    const parentCode = (await detail('superAdmin', parent)).code;
    expect((await detail('superAdmin', next)).code).toBe(`${parentCode} 004`);
  });

  test('the level follows the tree, whatever the client sends', async () => {
    // The web form used to send 1 for a top-level assignment and the seed 0, so "top-level only"
    // features (year transfer on the detail page) disappeared for assignments made in the form.
    const root = await createAssignment('superAdmin', { name: `Level ${RUN}`, level: 1 });
    const child = await createAssignment('superAdmin', { name: `Level ${RUN} a`, parentId: root, level: 7 });
    const grandchild = await createAssignment('superAdmin', { name: `Level ${RUN} b`, parentId: child, level: 1 });
    expect((await detail('superAdmin', root)).level).toBe(0);
    expect((await detail('superAdmin', child)).level).toBe(1);
    expect((await detail('superAdmin', grandchild)).level).toBe(2);
  });
});
