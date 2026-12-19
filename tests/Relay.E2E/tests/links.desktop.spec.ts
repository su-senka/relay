import { test, expect } from '@playwright/test';
import { api, createAssignment, detail } from '../lib/api';
import { RUN, USERS, storageStatePath } from '../lib/env';

/**
 * "Related to": a link made on one task shows on both and in both
 * histories; a reader who may not open the other task sees a stub; a year transfer keeps the
 * links, always to the old-year tasks.
 */

interface Link { id: number; target: { id: number; name: string } | null }

const links = (role: Parameters<typeof api>[0], id: number) => api<Link[]>(role, 'GET', `/assignments/${id}/links`);

test.describe('as a super-admin', () => {
  test.use({ storageState: storageStatePath('superAdmin') });

  test('a link added on one task shows on both and in both histories', async ({ page }) => {
    const a = await createAssignment('superAdmin', { name: `Related A ${RUN}` });
    const b = await createAssignment('superAdmin', { name: `Related B ${RUN}` });

    await page.goto(`/assignments/${a}`);
    await page.getByRole('button', { name: 'Add', exact: true }).click();
    const dialog = page.getByRole('dialog', { name: 'Add related task' });
    await dialog.getByRole('combobox', { name: 'Task' }).fill(`Related B ${RUN}`);
    await page.getByRole('option', { name: new RegExp(`Related B ${RUN}`) }).click();
    await dialog.getByRole('button', { name: 'Add', exact: true }).click();
    await expect(page.getByRole('link', { name: `Related B ${RUN}` })).toBeVisible();
    await expect(page.getByText('Related task added').first()).toBeVisible();

    await page.goto(`/assignments/${b}`);
    await expect(page.getByRole('link', { name: `Related A ${RUN}` })).toBeVisible();
    await expect(page.getByText('Related task added').first()).toBeVisible();
  });

  test('a year transfer keeps the links, each copy to the other old-year task', async () => {
    const a = await createAssignment('superAdmin', { name: `Moved related A ${RUN}` });
    const b = await createAssignment('superAdmin', { name: `Moved related B ${RUN}` });
    await api('superAdmin', 'POST', `/assignments/${a}/links`, { targetId: b });

    const item = (id: number) => ({ id, reservations: [], childrenToTransfer: [] });
    const result = await api<{ transferred: { originId: number; newId: number }[] }>(
      'superAdmin', 'POST', '/assignments/transfer?force=true',
      { assTransferData: [item(a), item(b)], authorGuid: USERS.superAdmin.guid },
    );
    const copyOf = (origin: number) => result.transferred.find((t) => t.originId === origin)!.newId;

    expect((await links('superAdmin', copyOf(a))).map((l) => l.target?.id)).toEqual([b]);
    expect((await links('superAdmin', copyOf(b))).map((l) => l.target?.id)).toEqual([a]);
    expect((await links('superAdmin', a)).map((l) => l.target?.id).sort()).toEqual([b, copyOf(b)].sort());
  });
});

test.describe('as a member of the department', () => {
  test.use({ storageState: storageStatePath('user') });

  test('a linked task the reader may not open is a stub, there and in the API', async ({ page }) => {
    const open = await createAssignment('superAdmin', { name: `Open ${RUN}` });
    const locked = await createAssignment('superAdmin', { name: `Locked ${RUN}`, solverGuids: [USERS.user2.guid] });
    await api('superAdmin', 'POST', `/assignments/${locked}/lock`, { rowVersion: (await detail('superAdmin', locked)).rowVersion });
    await api('superAdmin', 'POST', `/assignments/${open}/links`, { targetId: locked });

    await page.goto(`/assignments/${open}`);
    await expect(page.getByText("Related task you don\'t have access to")).toBeVisible();
    await expect(page.getByText(`Locked ${RUN}`)).toHaveCount(0);

    const seen = await links('user', open);
    expect(seen).toEqual([{ id: expect.any(Number), target: null }]);
  });
});
