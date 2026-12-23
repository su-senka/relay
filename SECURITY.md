# Security

## Reporting a vulnerability

Please don't open a public issue. Report it privately through
[GitHub's security advisories](https://github.com/su-senka/relay/security/advisories/new) instead.
Include what you found, how to reproduce it and the commit you tested.

You'll get an answer within a week. Once a fix is out, the advisory is published with credit to you,
unless you'd rather stay anonymous.

## Supported versions

Relay has no maintained release branches yet. Fixes go to `main` only.

## Scope

In scope: the API, the BFF, the web client and the local stack's defaults, if they could leak into a
real deployment.

Out of scope: the demo passwords and the local Keycloak realm in `src/Relay.AppHost/Realms`. They are
public on purpose and only meant for local development.
