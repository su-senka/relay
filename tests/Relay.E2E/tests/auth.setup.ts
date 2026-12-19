import { test as setup } from '@playwright/test';
import { signIn } from '../support/session';
import { users } from '../support/users';

for (const user of Object.values(users)) {
  setup(`sign in as ${user.username}`, async ({ page, baseURL }) => {
    await signIn(page, user, baseURL!);
    await page.context().storageState({ path: user.storageState });
  });
}
