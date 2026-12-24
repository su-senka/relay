# Relay

[![CI](https://github.com/su-senka/relay/actions/workflows/ci.yml/badge.svg)](https://github.com/su-senka/relay/actions/workflows/ci.yml)

Plan, assign and track work across departments. Tasks form a hierarchy: a department-level goal
breaks down into sub-tasks with a responsible person, solvers, coworkers and informed people. Each
task carries a deadline, review, sharing with other departments, attachments with online editing,
links and mentions, and a full change history. Everyone gets a My work page, and a department can
keep teams of people to add in one step.

The UI says "task"; the code, the API and the database say "assignment".

## Quick start

```bash
dotnet dev-certs https --trust     # once
dotnet run --project src/Relay.AppHost
```

Open https://localhost:7205 and sign in as `admin` or `member`. The password is `Relay123!`.
The Aspire dashboard opens alongside the app and shows every service, its logs and its traces.
[`docs/deploy-local.md`](docs/deploy-local.md) covers the stack, the seeded data and troubleshooting.

Needs the .NET 11 SDK, Node.js 22+ and Docker (or Podman).
To try it without installing anything, open it in a GitHub Codespace. See
[Codespaces](docs/deploy-local.md#in-a-github-codespace).

## Layout

```
src/Relay.AppHost          .NET Aspire: SQL Server, Keycloak, Mailpit, Collabora, API, BFF, Vite
src/Relay.ServiceDefaults  OpenTelemetry, health checks, service discovery, HTTP resilience
src/Relay.Web              BFF (YARP + OIDC, tokens in an HttpOnly cookie) and the React client
src/Relay.Api              REST API, Hangfire jobs, WOPI endpoints
src/Relay.Core             domain model, request handlers, validation, authorization
src/Relay.Infra            EF Core, people directory, mail, file storage, WOPI
tests/Relay.Unit           domain rules, authorization, messaging, mapping
tests/Relay.Integration    persistence and auditing against SQL Server (Testcontainers)
tests/Relay.E2E            Playwright, against the running stack
```

Stack: .NET 11 / C# 14 and EF Core 11 on SQL Server, with `hierarchyid` for the assignment tree.
Also FluentValidation, Hangfire with a transactional outbox, MailKit with Scriban templates, and
Collabora over WOPI. The client uses React 19, Vite, MUI and TanStack Query. Sign-in is OIDC; Keycloak
is the local identity provider. The API is versioned (`/api/v1`) and documented with OpenAPI and
Scalar.

## Domain

| Concept | Meaning |
|---|---|
| Department | Owns tasks and their numbering per year. A person belongs to at most one department. Someone in none sees only the tasks they are on and can't create top-level ones. |
| Section | A subdivision of a department that a task is filed under. |
| Position | A named management role in a department, held by one person. Position holders and department admins create top-level tasks. |
| Task (`Assignment`) | The unit of work: a code, a year, dates, people, progress, review state. |
| Roles on a task | Responsible (one), Solver, Coworker, Informed. A person holds one role per task. |
| Team | A named set of people in a department, added to a task's role in one step. |

## Configuration

`appsettings.json` and `appsettings.Development.json` in `src/Relay.Api` and `src/Relay.Web`. Under
the AppHost, connection strings and service addresses are injected, so Development needs no edits.

| Key | Purpose |
|---|---|
| `ConnectionStrings:relaydb` | SQL Server. |
| `JwtBearerSettings` | Token validation in the API: authority, issuer, audience. |
| `Authentication:Oidc` | The BFF's OIDC client. |
| `ReverseProxy` | YARP routes from the BFF to the API (and to Vite in Development). |
| `FileStorage` | Where attachment binaries live. Metadata is always in SQL. |
| `Wopi` | Collabora: host URL, editor URL, token secret, allowed frame origin. |
| `SmtpSettings` | Outgoing mail. |
| `Calendar` | Working days for deadlines and reminders: `TimeZone`, `ReminderTime`, `Holidays` (`None` or `Czech`) and `ExtraHolidays`. Mon–Fri, no holidays by default. |
| `Database:MigrateOnStartup`, `Database:SeedDemoData` | Development conveniences. Off by default. |

## Tests

```bash
dotnet test tests/Relay.Unit
dotnet test tests/Relay.Integration        # needs Docker
cd src/Relay.Web/ClientApp && npm test
cd tests/Relay.E2E && npm test             # needs the AppHost running
```

## Conventions

- Controllers stay thin. They send a request through `IMediator` (`Relay.Core/Common/Messaging`) to
  one handler in `Relay.Core`.
- `Relay.Core` takes no infrastructure dependency. Data access sits behind interfaces in
  `Relay.Core/Contracts`.
- Validation lives in FluentValidation validators. They run in the request pipeline before the
  handler.
- Every command needs an `IAuthorizer<>` or the `ISelfAuthorizedCommand` marker. An unclassified
  command fails startup, so authorization is fail-closed.
- Concurrency is handled by `RowVersion` on the entities that need it.
- Identity is the token's `sub`, read through `Relay.Core/Extensions/ClaimsPrincipalExtensions.cs`.
  The department claim is added on the API side from the database.
- The client's API types are generated. `ClientApp/openapi/v1.json` is the API's OpenAPI document,
  and `npm run gen:api` turns it into `src/api/generated/schema.ts`; `src/api/contracts.ts` gives those
  types the client's names. Change a DTO, then run the integration tests with `RELAY_UPDATE_OPENAPI=1`
  to rewrite the document, and `npm run gen:api`. CI fails when either is out of date.
- Package versions are central, in `Directory.Packages.props`.

## Documentation

| Document | Contents |
|---|---|
| [`docs/deploy-local.md`](docs/deploy-local.md) | Local stack, seeded data, tests, troubleshooting. |
| [`docs/change-log.md`](docs/change-log.md) | Release history. |
| [`CONTRIBUTING.md`](CONTRIBUTING.md) | Setup, checks before a pull request, conventions. |
| [`SECURITY.md`](SECURITY.md) | How to report a vulnerability. |

## Licence

[MIT](LICENSE).
