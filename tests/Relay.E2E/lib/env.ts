/** Addresses of the Aspire stack (dotnet run --project src/Relay.AppHost). */
export const WEB = process.env.E2E_WEB ?? 'https://localhost:7205';
export const API = process.env.E2E_API ?? 'https://localhost:7203/api/v1';
export const KEYCLOAK = process.env.E2E_KEYCLOAK ?? 'http://localhost:8080/realms/relay';
export const MAILPIT = process.env.E2E_MAILPIT ?? 'http://localhost:8025/api/v1';

export type Role = 'superAdmin' | 'departmentAdmin' | 'user' | 'user2' | 'otherDepartment' | 'otherDepartmentAdmin';

/** Seeded identities (src/Relay.AppHost/Realms/relay-realm.json + DemoDataSeeder). */
export const USERS: Record<Role, { login: string; password: string; guid: string; name: string; mail: string }> = {
  superAdmin: { login: 'admin', password: 'Relay123!', guid: '11111111-1111-1111-1111-111111111111', name: 'Demo Admin', mail: 'admin@example.com' },
  // Admin of department 1000 (Finance).
  departmentAdmin: { login: 'user03', password: 'Relay123!', guid: '88888888-8888-8888-8888-888888888888', name: 'Demo User 03', mail: 'user03@example.com' },
  user: { login: 'user01', password: 'Relay123!', guid: '66666666-6666-6666-6666-666666666666', name: 'Demo User 01', mail: 'user01@example.com' },
  user2: { login: 'user06', password: 'Relay123!', guid: 'bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb', name: 'Demo User 06', mail: 'user06@example.com' },
  // Department 2000 (Operations) and its admin.
  otherDepartment: { login: 'user02', password: 'Relay123!', guid: '77777777-7777-7777-7777-777777777777', name: 'Demo User 02', mail: 'user02@example.com' },
  otherDepartmentAdmin: { login: 'user04', password: 'Relay123!', guid: '99999999-9999-9999-9999-999999999999', name: 'Demo User 04', mail: 'user04@example.com' },
};

export const DEPARTMENTS = {
  finance: { id: 1, code: 1000, name: 'Finance' },
  operations: { id: 2, code: 2000, name: 'Operations' },
};

/**
 * The year the specs work in: the current one, as the app's default year is. Seeds, codes and dates
 * follow it, so the suite does not change meaning on 1 January.
 */
export const YEAR = new Date().getFullYear();
export const NEXT = YEAR + 1;
/** Two-digit year as in a code ("1000 26 001"). */
export const yy = (year: number) => String(year % 100).padStart(2, '0');

export const storageStatePath = (role: Role) => `.auth/${role}.json`;

/** Unique per run, so reruns against the same database never collide on names. */
export const RUN = new Date().toISOString().slice(11, 19).replace(/:/g, '');
