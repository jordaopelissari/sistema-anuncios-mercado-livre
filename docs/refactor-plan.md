# Refactor Plan

Branch: `refactor`, cut from `main`. One pull request at the end, opened only
when the refactor is complete and validated. No intermediate pull requests.

## Backend structure

Five projects, dependencies pointing inward:

- `Api` — HTTP surface only: controllers, request/response contracts, auth,
  composition root. No business rules, no data access.
- `Domain` — entities, value objects, domain rules and interfaces. No
  framework or infrastructure dependencies.
- `Service` — use cases and application logic, orchestrating Domain and
  Repository. No SQL, no HTTP types.
- `Repository` — data access only (Dapper over stored procedures). No
  business rules.
- `Worker` — background host for scheduled and queued work. Reuses Service
  and Repository; contains no business logic of its own.

## Two deployables

Only two published artifacts: `Api` and `Worker`. Domain, Service and
Repository ship as libraries inside them, never as separate deployments.

## Scheduling

Quartz.NET in the Worker for all recurring jobs (polling reconciliation,
token refresh, cleanups), with persistent job store, misfire handling and
per-job concurrency limits. No ad-hoc timers or `BackgroundService` loops
for scheduled work.

## API versioning

All endpoints under `/api/v1`. Breaking changes go to a new version prefix;
`/api/v1` contracts stay stable once published.

## Code rules

- Zero comments in code. Names and structure carry the meaning; rationale
  lives in docs and commit messages.
- English everywhere in code: identifiers, routes, tables, columns,
  procedures, logs and error codes. User-facing text stays in pt-BR.
- Seed data runs only when the mock integration is enabled. With the real
  integration on, no seed is applied, ever.

## Identity

Keycloak remains the identity provider, hardened as part of the refactor:

- Cloudflare Turnstile on sign-up and login-facing public flows, validated
  server-side.
- Google sign-in (SSO) offered when the account email is a Google account;
  email + password stays the base, optional TOTP/passkey unchanged.
- Admin surfaces stay unreachable from the public internet.

## Frontend / mobile

- Mobile navigation and dense screens use an accordion (sanfona) pattern:
  collapsible sections instead of long flat scrolls.
- Icon-first actions on mobile, with accessible labels; text labels return
  on wider screens.
- Same visual identity across public home, Keycloak theme and logged panel,
  in both themes.

## CI/CD — do not break it

The pipeline is production infrastructure, not refactor surface:

- Workflow, deploy and Cloudflare Pages changes are minimal, isolated and
  validated end to end before they land. No drive-by edits, no bundling
  pipeline changes into refactor commits.
- Keep `docs/github-workflows/deploy.yml` in sync with the active workflow,
  without reintroducing known breakage: no invalid `env` context usage, no
  `rsync`, and never drop creation of the `mpia-net` network.
- If a refactor step needs a pipeline change, it gets its own commit and a
  verified green run before anything else builds on it.

## Validation

- CI green on the branch at every step; a commit is not done on red CI.
- Functional validation as a real user, mobile included.
- Authorized pentest as part of validation, before the pull request:
  store isolation, plan/permission ceilings, token leakage, forged
  webhooks, sign-up/login flows (Google, TOTP, passkey), injection,
  headers and tunnel exposure, unauthenticated surface. Findings fixed or
  explicitly accepted before merge.
- Mock stays on until validation passes; real integration only after.

## Delivery

Single pull request `refactor` → `main` at the end, with the full diff,
validation evidence and pentest summary. Merge only on explicit approval.
