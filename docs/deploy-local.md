# Local stack

One command brings up everything with .NET Aspire. No hosts-file entries, no `.env`, no external
accounts.

## Prerequisites

- .NET 11 SDK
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
| Collabora | http://localhost:9980 | Online editing of attachments. Turn it off with `Relay__Collabora=false`. |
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

## In a GitHub Codespace

For trying the app without running it on your own machine. It's free within the monthly Codespaces
quota of a personal account (120 core-hours, which is about 30 hours on the 4-core machine this
needs). Check the current numbers under Settings → Billing, and set the Codespaces spending limit to
$0 so going over quota can never cost anything.

1. On the repo page, choose Code → Codespaces → New codespace. Pick the 4-core / 16 GB machine.
   The first build runs `.devcontainer/devcontainer.json`: .NET, Node, Docker, a dev certificate,
   and `dotnet restore`. It takes a few minutes.
2. In the codespace terminal:

   ```bash
   dotnet run --project src/Relay.AppHost
   ```

3. Open the Ports tab and click the address next to Relay (port 5205):
   `https://<codespace>-5205.app.github.dev`. The plain `https://<codespace>.github.dev` address is
   the editor, not the app. Sign in as `admin` or `member` with `Relay123!`.

The Aspire dashboard is the address on port 17205. Its login link is printed in the terminal. Swap
`localhost:17205` in that link for the forwarded address.

What changes in a codespace:

- The AppHost sees `CODESPACE_NAME` and builds the public addresses from it:
  `https://<codespace>-5205.app.github.dev` for the app and `-8080` for Keycloak. The realm's
  redirect URLs, the token issuer and the app's own links all follow from those.
- The forwarded ports stay private, so only you can open them while you're signed in to GitHub.
- Collabora is off, because it doesn't fit in 16 GB next to SQL Server. Attachments upload and
  download normally, only online editing is unavailable. `Relay__Collabora=true` turns it back on,
  but the editor frame isn't wired to the forwarded addresses yet.
- The E2E suite targets `localhost`, so it doesn't run against a codespace yet.

Stop the codespace when you're done (Codespaces → Stop, or it stops by itself after 30 idle minutes).
A stopped codespace keeps its database and only counts against the storage quota. Deleting it frees
that too, and the next one seeds from scratch.

## Working days

Deadlines, reminders and the "working days left" in mails count working days from the `Calendar`
section of `src/Relay.Api/appsettings.json`:

```json
"Calendar": {
  "TimeZone": "UTC",
  "ReminderTime": "06:00",
  "Holidays": "None",
  "ExtraHolidays": []
}
```

`TimeZone` is a time zone id (`UTC`, `Europe/Prague`, ...), and the reminder job runs at
`ReminderTime` in it. Weekends are always off. `Holidays` picks a built-in set, `None` or `Czech`
(fixed holidays plus Good Friday and Easter Monday), and `ExtraHolidays` adds dates as `yyyy-MM-dd`.
A wrong time zone or holiday set name stops the API at startup.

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

The E2E suite runs against the seeded data, so start from a fresh database. It signs in through
Keycloak as `admin` (super admin), `user03` and `user04` (admins of Finance and Operations) and
`user01`, `user02`, `user06`, and reads the mail it triggers from Mailpit. The browser runs in `en-GB`
and UTC. Point it at another address with `RELAY_BASE_URL`.

## Reset

| What | How |
|---|---|
| Re-seed the database | Stop the AppHost, delete the `relay-sql-data` volume (`docker volume rm relay-sql-data`) and start it again. Do this too after pulling a change that rewrote `InitialCreate`: the API won't migrate a database made from an older one. |
| Re-import the realm | Remove the persistent `keycloak` container from the dashboard or with Docker, then restart. Keycloak imports a realm only when the realm doesn't exist yet. |
| Schema change | `dotnet ef migrations add <Name> --project src/Relay.Infra --output-dir Persistence/Migrations`. The API applies it on its next start. |

## Troubleshooting

| Symptom | Cause |
|---|---|
| Browser warns about the certificate | Run `dotnet dev-certs https --trust`. |
| Sign-in loops back to Keycloak | Port 8080 is taken by something else, so the issuer doesn't match. Free the port. |
| Codespace: sign-in page doesn't load, or the dashboard shows Keycloak on `https://localhost:8080` | The Keycloak container is left over from an older AppHost. Remove it with `docker rm -f $(docker ps -aq --filter name=keycloak)` and start the AppHost again. |
| Vite overlay: "Failed to resolve import @mui/..." | `node_modules` is half-installed, usually from two installs at once. Stop the AppHost, run `rm -rf src/Relay.Web/ClientApp/node_modules && npm ci --prefix src/Relay.Web/ClientApp`, start again. |
| Codespace: Keycloak says "Invalid parameter: redirect_uri" | The realm was imported before the codespace address was known. Remove the `keycloak` container and restart the AppHost. |
| The name shows as "Unknown user" | The person's GUID is not in `People`. Re-seed, or check that the realm user ids match `DemoDataSeeder`. |
| Attachments won't open in Collabora | Collabora can't reach the API at `host.docker.internal:5195`. On Linux, add `--add-host=host.docker.internal:host-gateway` to the container. |
| SQL Server container exits | It needs about 2 GB of memory. Raise the Docker VM limit. |
