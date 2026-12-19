# Relay

Plan, assign and track work across departments. Assignments form a hierarchy: a department-level
goal breaks down into sub-assignments with solvers, coworkers and informed people. Each assignment
carries due dates, review, sharing with other departments, attachments with online editing, and
a full change history.

## Quick start

```bash
dotnet dev-certs https --trust     # once
dotnet run --project src/Relay.AppHost
```

Open https://localhost:7205 and sign in as `admin` or `member`. The password is `Relay123!`.
The Aspire dashboard opens alongside the app and shows every service, its logs and its traces.
[`docs/deploy-local.md`](docs/deploy-local.md) covers the stack, the seeded data and troubleshooting.

Needs the .NET 10 SDK, Node.js 22+ and Docker (or Podman).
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

Stack: .NET 10 / C# 14 and EF Core 10 on SQL Server, with `hierarchyid` for the assignment tree.
Also FluentValidation, Hangfire with a transactional outbox, MailKit with Scriban templates, and
Collabora over WOPI. The client uses React 19, Vite, MUI and TanStack Query. Sign-in is OIDC; Keycloak
is the local identity provider. The API is versioned (`/api/v1`) and documented with OpenAPI and
Scalar.

## Domain

| Concept | Meaning |
|---|---|
| Department | Owns assignments and their numbering per year. People belong to one department. |
| Section | A subdivision of a department that an assignment is filed under. |
| Position | A named management role in a department, held by one person. Recorded as an assignment's issuer. |
| Assignment | The unit of work: a code, a year, dates, people, progress, review state. |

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
- The TypeScript contracts in `src/Relay.Web/ClientApp/src/api/contracts.ts` mirror the C# contracts
  by hand. Change a DTO and you change both sides.
- Package versions are central, in `Directory.Packages.props`.

## Documentation

| Document | Contents |
|---|---|
| [`docs/deploy-local.md`](docs/deploy-local.md) | Local stack, seeded data, tests, troubleshooting. |
| [`docs/change-log.md`](docs/change-log.md) | Release history. |
