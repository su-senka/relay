import { API, KEYCLOAK, MAILPIT, WEB } from './env';

async function waitFor(what: string, probe: () => Promise<boolean>, timeoutMs: number) {
  const until = Date.now() + timeoutMs;
  while (Date.now() < until) {
    try {
      if (await probe()) return;
    } catch {
      // not up yet
    }
    await new Promise((r) => setTimeout(r, 2000));
  }
  throw new Error(`${what} did not come up within ${timeoutMs / 1000}s. Is the AppHost running (dotnet run --project src/Relay.AppHost)?`);
}

/** Waits for the Aspire stack the specs run against. It is started separately, not by the suite. */
export async function up() {
  await waitFor('Keycloak', async () => (await fetch(`${KEYCLOAK}/.well-known/openid-configuration`)).ok, 300_000);
  await waitFor('Mailpit', async () => (await fetch(`${MAILPIT}/messages?limit=1`)).ok, 120_000);
  // Healthy only after migrations and the demo seed have run.
  await waitFor('API', async () => (await fetch(API.replace('/api/v1', '/healthz'))).ok, 600_000);
  await waitFor('Web', async () => (await fetch(WEB)).status < 500, 120_000);
}
