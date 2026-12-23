# Contributing

Issues and pull requests are welcome. For anything bigger than a fix, open an issue first so we can
agree on the approach before you write it.

## Setup

You need the .NET 11 SDK, Node.js 22+ and Docker (or Podman). Then:

```bash
dotnet dev-certs https --trust     # once
dotnet run --project src/Relay.AppHost
```

[`docs/deploy-local.md`](docs/deploy-local.md) covers the stack, the seeded data and troubleshooting.
A GitHub Codespace works too if you don't want to install anything.

## Before you open a pull request

```bash
dotnet build
dotnet test tests/Relay.Unit
dotnet test tests/Relay.Integration          # needs Docker
cd src/Relay.Web/ClientApp && npm run lint && npm test && npm run build
```

CI runs the same steps. The E2E suite (`tests/Relay.E2E`) needs a running AppHost and isn't part of
CI, so run it yourself if you changed sign-in, the BFF or a main page.

## Conventions

- Keep pull requests to one change. Small commits with a subject that says what the commit does.
- Code style is in `.editorconfig`, and in ESLint and Prettier for the client. Run `npm run format` in
  `src/Relay.Web/ClientApp`.
- Package versions live in `Directory.Packages.props` only. Don't put a `Version` on a
  `PackageReference`.
- The README's [Conventions](README.md#conventions) cover the architecture rules: thin controllers,
  no infrastructure in `Relay.Core`, fail-closed authorization, hand-kept TypeScript contracts.
- A user-visible change gets a line in [`docs/change-log.md`](docs/change-log.md) under
  `[Unreleased]`.

## Licence

By contributing you agree that your work is released under the [MIT licence](LICENSE).
