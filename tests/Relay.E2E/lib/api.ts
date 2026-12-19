import { API, KEYCLOAK, USERS, YEAR, type Role } from './env';

const tokens = new Map<Role, { token: string; expires: number }>();

/** Password grant against the dev realm; tests use it to build data the UI then shows. */
export async function token(role: Role): Promise<string> {
  const cached = tokens.get(role);
  if (cached && cached.expires > Date.now() + 10_000) return cached.token;

  const u = USERS[role];
  const res = await fetch(`${KEYCLOAK}/protocol/openid-connect/token`, {
    method: 'POST',
    body: new URLSearchParams({
      grant_type: 'password', client_id: 'relay-web', client_secret: 'relay-dev-secret',
      username: u.login, password: u.password, scope: 'openid relay-api',
    }),
  });
  if (!res.ok) throw new Error(`token for ${u.login}: ${res.status} ${await res.text()}`);
  const body = (await res.json()) as { access_token: string; expires_in: number };
  tokens.set(role, { token: body.access_token, expires: Date.now() + body.expires_in * 1000 });
  return body.access_token;
}

export class ApiError extends Error {
  readonly status: number;
  readonly body: string;

  constructor(status: number, body: string, what: string) {
    super(`${what} -> ${status}: ${body.slice(0, 500)}`);
    this.status = status;
    this.body = body;
  }
}

export async function api<T = unknown>(role: Role, method: string, path: string, body?: unknown): Promise<T> {
  const res = await fetch(API + path, {
    method,
    headers: {
      Authorization: `Bearer ${await token(role)}`,
      ...(body !== undefined ? { 'Content-Type': 'application/json' } : {}),
    },
    body: body !== undefined ? JSON.stringify(body) : undefined,
  });
  const text = await res.text();
  if (!res.ok) throw new ApiError(res.status, text, `${method} ${path}`);
  return (text ? JSON.parse(text) : undefined) as T;
}

/** Same call, but hands back the status instead of throwing: for the "API must refuse" checks. */
export async function apiStatus(role: Role, method: string, path: string, body?: unknown) {
  try {
    return { status: 200, body: await api(role, method, path, body) as unknown };
  } catch (e) {
    if (e instanceof ApiError) {
      let parsed: unknown = e.body;
      try { parsed = JSON.parse(e.body); } catch { /* plain text */ }
      return { status: e.status, body: parsed };
    }
    throw e;
  }
}

export interface CreateInput {
  name: string;
  parentId?: number | null;
  /** Ignored by the server (the level follows from the parent); only for proving that. */
  level?: number;
  dateStarted?: string;
  dateOfExpectedCompletion?: string;
  description?: string;
  categoryId?: number | null;
  sectionIds?: number[];
  responsibleGuid?: string | null;
  solverGuids?: string[];
  coworkersGuids?: string[];
  informedGuids?: string[];
  departmentIds?: number[];
  year?: number;
  /** A reservation to take the number from (its `guid` from GET /reservations). */
  reservedNumberGuid?: string | null;
  tags?: { id: number; name: string }[];
}

/** A valid assignment by default; override only what the test is about. */
export async function createAssignment(role: Role, input: CreateInput): Promise<number> {
  const body = {
    percentFinished: 0,
    // The whole current year: started before any today, so a sub-task made today fits under it.
    year: YEAR,
    dateStarted: `${YEAR}-01-01T00:00:00Z`,
    dateOfExpectedCompletion: `${YEAR}-12-31T00:00:00Z`,
    description: '',
    categoryId: 1,
    sectionIds: [1],
    responsibleGuid: input.parentId ? null : USERS[role].guid,
    solverGuids: [USERS.user.guid],
    coworkersGuids: [],
    informedGuids: [],
    departmentIds: [2],
    tags: [],
    ...input,
  };
  const res = await api<{ id: number }>(role, 'POST', '/assignments', body);
  return res.id;
}

export interface Person { guid: string; displayName: string }

export interface Detail {
  id: number; name: string; code: string; state: number; percentFinished: number; parentId: number | null; level: number;
  dateStarted: string; dateOfExpectedCompletion: string; description: string; rowVersion: string;
  category: { id: number; name: string } | null; owner: Person | null;
  solverList: Person[]; coworkers: Person[]; informed: Person[];
  sections: { id: number; name: string }[]; tags: { id: number; name: string }[];
}

export const detail = (role: Role, id: number) => api<Detail>(role, 'GET', `/assignments/detail/${id}`);

/** The scalar fields an inline edit changes, each `{ from, to }`. */
const SCALARS = ['name', 'description', 'state', 'dateStarted', 'dateOfExpectedCompletion', 'percentFinished'] as const;

/**
 * A PATCH body from the current detail: each field in `changes` as `{ from: now, to: changes[field] }`,
 * plus `note`. For calls expected to fail, with `patchStatus`.
 */
export async function patchBody(role: Role, id: number, changes: Record<string, unknown>) {
  const d = await detail(role, id);
  const body: Record<string, unknown> = { note: (changes.note as string | undefined) ?? null };
  for (const field of SCALARS)
    if (field in changes) body[field] = { from: d[field], to: changes[field] };
  return body;
}

export const patchStatus = async (role: Role, id: number, changes: Record<string, unknown>) =>
  apiStatus(role, 'PATCH', `/assignments/${id}`, await patchBody(role, id, changes));

/**
 * An edit as the detail page makes it: the scalar fields in one PATCH (with the note), then the
 * people as additions and removals. `newCoworkers` / `newInformed` are the whole new list, as the
 * old edit request had them; `solverList` the one Solver.
 */
export async function editAssignment(role: Role, id: number, changes: Record<string, unknown> = {}) {
  const d = await detail(role, id);
  if (SCALARS.some((f) => f in changes)) await api(role, 'PATCH', `/assignments/${id}`, await patchBody(role, id, changes));

  const roles = [
    ['newCoworkers', d.coworkers, 3],
    ['newInformed', d.informed, 4],
  ] as const;
  for (const [key, now, role_] of roles) {
    const wanted = changes[key] as Person[] | undefined;
    if (!wanted) continue;
    for (const p of now.filter((x) => !wanted.some((w) => w.guid === x.guid)))
      await api(role, 'DELETE', `/assignments/${id}/people/${p.guid}?role=${role_}`);
    for (const p of wanted.filter((w) => !now.some((x) => x.guid === w.guid)))
      await api(role, 'POST', `/assignments/${id}/people`, { guid: p.guid, role: role_ });
  }
  const solver = (changes.solverList as Person[] | undefined)?.[0];
  if (solver) await api(role, 'PUT', `/assignments/${id}/solver`, { guid: solver.guid });
}

export async function review(role: Role, id: number, action: 0 | 1 | 2, note: string | null = null) {
  const d = await detail(role, id);
  return api(role, 'POST', '/assignments/review', { id, action, note, rowVersion: d.rowVersion });
}

/** Uploads a small text file to the assignment and returns the attachment's id. */
export async function uploadAttachment(role: Role, assignmentId: number, fileName: string, content = 'attachment content'): Promise<number> {
  const form = new FormData();
  form.append('metadata', JSON.stringify({ assignmentId, dateInserted: new Date().toISOString() }));
  form.append('file', new Blob([content], { type: 'text/plain' }), fileName);
  const res = await fetch(`${API}/attachments`, {
    method: 'POST', headers: { Authorization: `Bearer ${await token(role)}` }, body: form,
  });
  if (res.status >= 300) throw new ApiError(res.status, await res.text(), `POST /attachments (${fileName})`);
  const list = await api<{ attachments: { id: number; safeFileName: string }[] }>(role, 'GET', `/attachments?assignmentId=${assignmentId}`);
  return list.attachments.find((a) => a.safeFileName === fileName)!.id;
}
