// Mirrors src/Relay.AppHost/Realms/relay-realm.json and DemoDataSeeder: the Keycloak user id is the
// seeded person's GUID, so a sign-in lands on a real person with a department.
export const password = 'Relay123!';

export const users = {
  admin: {
    username: 'admin',
    id: '11111111-1111-1111-1111-111111111111',
    name: 'Demo Admin',
    departmentCode: 1000,
    storageState: '.auth/admin.json',
  },
  member: {
    username: 'member',
    id: '22222222-2222-2222-2222-222222222222',
    name: 'Demo Member',
    departmentCode: 2000,
    storageState: '.auth/member.json',
  },
} as const;

export type DemoUser = (typeof users)[keyof typeof users];
