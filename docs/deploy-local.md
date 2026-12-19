# Local stack

One command brings up everything with .NET Aspire. No hosts-file entries, no `.env`, no external
accounts.

## Prerequisites

- .NET 10 SDK
- Node.js 22 or newer
- Docker Desktop, or Podman with the Docker API enabled
- A trusted ASP.NET Core dev certificate: `dotnet dev-certs https --trust`

## Run

```bash
dotnet run --project src/Relay.AppHost
```

The AppHost opens the Aspire dashboard. It lists every resource with its logs, traces and metrics.
The first start pulls the container images and runs `npm install` for the client, so it takes a while.

| Resource | Address | Notes |
|---|---|---|
| Relay | https://localhost:7205 | The BFF. Open the app here. |
| API | https://localhost:7203/scalar | OpenAPI reference (Development only). |
| Keycloak | http://localhost:8080 | Admin credentials are in the dashboard, under the `keycloak` resource parameters. |
| Mailpit | http://localhost:8025 | Catches all outgoing mail. |
| Collabora | http://localhost:9980 | Online editing of attachments. |
| SQL Server | dynamic port | The connection string is injected as `ConnectionStrings__relaydb`. |

SQL Server and Keycloak run as persistent containers. They survive an AppHost restart, so later starts
are quick and the data stays.

## How requests flow

The browser talks only to the BFF at `https://localhost:7205`. The BFF:

- runs the OIDC sign-in against Keycloak and keeps the tokens in an encrypted HttpOnly cookie;
- forwards `/api/*` and `/hangfire/*` to the API with the access token attached;
- in Development, forwards every other path to the Vite dev server, so hot reload works and the page
  shares one origin with the sign-in callback and the Collabora frame.

Keycloak listens on a fixed port, 8080. That keeps the issuer `http://localhost:8080/realms/relay`
the same for the browser and the API.

## Seeded data

On first start in Development, the API applies EF migrations and runs `DemoDataSeeder`
(`Database:MigrateOnStartup` and `Database:SeedDemoData` in `appsettings.Development.json`).

The realm is in `src/Relay.AppHost/Realms/relay-realm.json`. Each user's Keycloak id equals the
seeded person's GUID, so a sign-in lands on a real person. Every password is `Relay123!`.

| User | Role | Department |
|---|---|---|
| `admin` | SuperAdministrator | Finance (1000) |
| `member` | — | Operations (2000) |
| `solver`, `coworker`, `manager` | — | Finance (1000) |
| `user01`–`user10` | — | alternating Finance and Operations |

Name and email come from the token. They are written to `People` at each sign-in. Department
membership is managed in the app (Admin → Departments), not in Keycloak.

On top of that, the seeder generates about 40 people and 180 assignments with comments. The random
seed is fixed, so the data is the same on every machine.

## Running parts on their own

Each project still runs without the AppHost. It needs the containers above to be reachable at the
addresses in its `appsettings.Development.json`.

```bash
dotnet run --project src/Relay.Api      # https://localhost:7203
dotnet run --project src/Relay.Web      # https://localhost:7205
cd src/Relay.Web/ClientApp && npm run dev
```

Outside the AppHost, the API needs `ConnectionStrings__relaydb` set. Run alone, the Vite dev server
proxies `/bff`, `/api` and the OIDC callbacks to the BFF at `BFF_URL` (default
`https://localhost:7205`).

## Tests

```bash
dotnet test tests/Relay.Unit                 # no dependencies
dotnet test tests/Relay.Integration          # starts SQL Server through Testcontainers
cd src/Relay.Web/ClientApp && npm test       # Vitest

# end to end, against a running AppHost
cd tests/Relay.E2E
npm install && npx playwright install chromium
npm test
```

The E2E suite signs in through Keycloak as `admin` and `member`, then checks the session, the API
proxy and the main pages. Point it at another address with `RELAY_BASE_URL`.

## Reset

| What | How |
|---|---|
| Re-seed the database | Delete the `relay-sql-data` volume (`docker volume rm relay-sql-data`) and restart the AppHost. |
| Re-import the realm | Remove the persistent `keycloak` container from the dashboard or with Docker, then restart. Keycloak imports a realm only when the realm doesn't exist yet. |
| Schema change | `dotnet ef migrations add <Name> --project src/Relay.Infra --output-dir Persistence/Migrations`. The API applies it on its next start. |

## Troubleshooting

| Symptom | Cause |
|---|---|
| Browser warns about the certificate | Run `dotnet dev-certs https --trust`. |
| Sign-in loops back to Keycloak | Port 8080 is taken by something else, so the issuer doesn't match. Free the port. |
| The name shows as "Unknown user" | The person's GUID is not in `People`. Re-seed, or check that the realm user ids match `DemoDataSeeder`. |
| Attachments won't open in Collabora | Collabora can't reach the API at `host.docker.internal:5195`. On Linux, add `--add-host=host.docker.internal:host-gateway` to the container. |
| SQL Server container exits | It needs about 2 GB of memory. Raise the Docker VM limit. |
