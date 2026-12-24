# Changelog

Notable changes to Relay are documented in this file.
The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/).

## [Unreleased]

### Changed

- **Feature set.** Relay now carries everything of the last handover release, rebuilt on this
  stack: My work (`/my-work`), teams, links between tasks and `#` refs in text, mentions with their
  own notice, inline editing on the detail page, carry-over to the next year from the admin console
  and the detail, review approval by level, per-task and app-wide notification switches, the mail
  allow-list in the admin console, the in-app manual, the print report, and the reworked dashboard,
  lists and hierarchy view. The UI calls an assignment a task.
- **Domain names.** Unit is now Department, Centre is Section, Manager function is Position and
  Group is Team, across entities, tables, routes (`/api/v1/departments`, `/sections`, `/positions`,
  `/teams`), the client and the mail templates. The roles on a task are Responsible, Solver,
  Coworker and Informed. The migration history is squashed into one `InitialCreate`, so an existing
  local database has to be re-seeded.
- **Departments.** Membership is managed in the app, from the person page and from a department's
  Members panel. A super admin assigns anyone anywhere and moves people between departments; a
  department admin adds and removes people in their own department only. Someone in no department
  sees only the tasks they are on, gets a banner saying so, and can't create top-level tasks.
- **Working days** come from the `Calendar` configuration: Monday to Friday with no holidays by
  default, and an optional built-in Czech set.
- **People.** Sign-in is the source of truth. Each sign-in upserts the person's name, email and
  username from the token, keyed by `sub`. Department membership is managed in the app, and the API
  adds it as a claim. The people picker searches the local `People` table, with a short cache in
  front.
- **Local stack.** Docker Compose is replaced by a .NET Aspire AppHost. It runs SQL Server, Keycloak,
  Mailpit and Collabora as containers, and the API, the BFF and Vite on the host. In Development the
  BFF serves the client through YARP, so the app, the sign-in callback and the Collabora frame share
  one origin. The `/etc/hosts` entry is gone.
- **Messaging.** MediatR, whose licence is now commercial, is replaced by a small in-house mediator
  with the same request, handler and pipeline-behaviour shape.
- **API versioning** moved to `Asp.Versioning` with one OpenAPI document per version. Swashbuckle
  and Newtonsoft.Json are gone. OpenAPI and Scalar are served in Development only.
- **Packages** are managed centrally in `Directory.Packages.props`, with transitive pinning for
  vulnerable dependencies.
- **Text.** The client, server messages, mail templates and tests are in English. Dates show as
  `30 Jun 2026`, and names sort by invariant rules on the server like they do in the client.
- **Exports.** CSV files are comma-separated with ISO dates (`2026-07-01`) and invariant numbers,
  still UTF-8 with a BOM. XLSX date cells use the same ISO pattern.
- **API.** A section's and a category's name come as `name`; they were `milName` and `catName`.
- Detailed EF errors and sensitive-data logging are on in Development only. They used to be on
  everywhere.

### Added

- MIT licence, a contributing guide, a security policy and issue and PR templates.
- CI on GitHub Actions: build, unit and integration tests, and the client's lint, tests and build.
  CodeQL for C#, TypeScript and the workflows, and Dependabot for NuGet, npm and Actions.
- `Relay.ServiceDefaults`: OpenTelemetry (traces, metrics, logs over OTLP), `/health` and `/alive`,
  service discovery and standard HTTP resilience for every service.
- `tests/Relay.E2E`: a Playwright suite covering sign-in through Keycloak, the session, the API
  proxy's CSRF and auth rules, and the main pages.
- Mailpit in the local stack, catching all outgoing mail.
- A devcontainer, so the whole stack runs in a GitHub Codespace. The AppHost picks up the forwarded
  addresses, and Collabora can be switched off with `Relay:Collabora`.
- The client's API types are generated from the OpenAPI document (`npm run gen:api`), which an
  integration test keeps equal to what the API serves. The document now has every JSON response's
  type, plain integers, enum names, and which properties can be left out.

### Removed

- The LDAP directory, the SharePoint file storage, APNs push with device tokens, the mobile client
  version gate, and the fake services that stood in for them locally. Push dispatch is a no-op until
  Web Push lands.
- Linux server deployment material, Dockerfiles and the Compose file.
- Customer-specific names, demo people's names and the old product name, from code, seed data and
  the realm.

## [0.1.0] - 2026-09-25

First tracked release. Describes the state of the code rather than the path taken to it.

### Added

- **Assignments.** Hierarchical assignments stored with `hierarchyid`, coded per unit and year, with
  subtasks, progress roll-up to ancestors, pinning, review submit/approve/reject, transfer into the
  next year, and post-creation unit sharing. Soft delete preserves temporal history and returns the
  code to the unit/year sequence.
- **Authorization.** Fail-closed by construction: every command needs an `IAuthorizer<>` or the
  `ISelfAuthorizedCommand` marker, and an unclassified one fails startup. Visibility is unit-wide for
  unit members and involvement-based for users whose claims carry no unit.
- **Auditing.** Domain events are drained at `SaveChanges`, stamped with actor and time, and written
  to an append-only change log plus a notification outbox.
- **Attachments.** Metadata in SQL Server, binaries behind `FileStorage:Provider` — local filesystem
  or SharePoint. Online editing via Collabora over WOPI using signed, expiring tokens.
- **Notifications.** In-app, email (MailKit with Scriban templates) and APNs push with device-token
  registration, dispatched from the outbox by Hangfire.
- **Identity.** OIDC against Keycloak: a production realm federated to Active Directory and a
  local realm with fixed demo users. Tokens live in an encrypted HttpOnly cookie in
  the BFF and never reach the browser. People are keyed by AD objectGUID, and AD is queried directly
  for display names and the people picker.
- **Profile photos.** Self-service upload normalised to a 256×256 JPEG with EXIF stripped, plus a
  batched `photo-versions` endpoint so people lists stay one round trip.
- **Web client.** React 19 SPA (Vite, Material UI) served through an ASP.NET Core BFF.
- **Local stack.** `docker compose up` brings up Keycloak, SQL Server, the API, the web app and
  Collabora from a clean checkout, running migrations and demo seeding on first boot.
- **Deployment material** under `final/`: an offline install bundle for Podman/Quadlet, Caddy
  configuration, the production Keycloak realm, and the blue-green data migration with its ETL.
