# Merchant Web

The merchant web app: point of sale, stock, purchasing, customer and supplier accounts, tills, subscription and
offline selling for shop owners and staff. It is a client-rendered Angular PWA (project name `INVENTORY`) that talks
only to the [merchant API](../../backend/sankrav-retail/README.md). Shared UI and API types come from
[`@sankrav.retail/ui` and `@sankrav.retail/api`](../shared/README.md).

Architecture, storage, service-worker, and offline invariants: [architecture_doc/architecture.md](architecture_doc/architecture.md).

Run `bun run lint` from `src/frontend` after `bun install --frozen-lockfile`. ESLint checks TypeScript and Angular templates. Stylelint checks CSS and SCSS. Warnings and unused exceptions fail the check. See [frontend checks](../../../scripts/quality/README.md).

## Commands

Run from `src/frontend/sankrav-retail`. Use Bun only (never `npm` or `yarn`); toolchain and library versions are pinned in
the workspace (`src/frontend`) and app `package.json` (`packageManager`, `engines`, `dependencies`) with the single `src/frontend/bun.lock`.

```bash
bun install
bun run start                        # dev server, http://localhost:4200
bun run build                        # app, wrapped service worker, compressed copies and server bundle
bun run serve                        # built server, http://localhost:4000
bun run test --watch=false           # all unit specs (Vitest)
bun run test --run <path-fragment>   # some specs
```

CI (`.github/workflows/build.yml`) runs `bun run build` and `bun run test --watch=false`.

## Configuration

`bun run start` calls the merchant API directly at `http://localhost:5277` (`src/environments/environment.ts`).
For real sign-in, use the [local Account stack](../../backend/sankrav-retail/README.md). A plain development server
can run mocked browser journeys. Sankrav Account requires the registered HTTPS origin and host-only cookies.
A production build uses relative `/api` and `/hubs` paths and needs no rebuild when the API moves.

The built server reads:

| Variable | Default | Purpose |
|---|---|---|
| `API_ORIGIN` | unset | Merchant API origin. `/api` and `/hubs`, WebSocket upgrades included, are proxied to it. Unset, no proxy is mounted. |
| `PORT` | `4000` | Listening port. |
| `WEB_BIND_HOST` | all interfaces | Listening address. |
| `PUBLIC_ORIGIN` | unset | The registered HTTPS origin served by the TLS edge. |
| `TRUSTED_EDGE` | unset | Comma-separated ingress IPs or dedicated private CIDRs. Required for hosted origins. |
| `RECEIVER_ORIGIN`, `RECEIVER_TARGET` | unset | Distinct Account delivery HTTPS origin and internal listener. Configure together on Azure Dev. |
| `ANDROID_PACKAGE`, `ANDROID_CERT_SHA256` | unset | Signed Android package and comma-separated colon-delimited SHA-256 certificate fingerprints for verified links. |
| `APPLE_APP_ID` | unset | Team ID followed by a period and the signed iOS bundle ID for Universal Links. |

The proxy keeps the API on the page's origin, so there is no CORS configuration. In the Docker stack the app runs
as `frontend` on `http://127.0.0.1:4000` (`SANKRAV_RETAIL_WEB_PORT`); see the [root README](../../../README.md).

A local build cannot issue offline sales unless built with `--define IB_OFFLINE_PERMIT_PUBLIC_KEYS=...` pinning the
permit signing key's public half (base64 DER SPKI). See
[offline-permit-finalization-fixture.ts](tests/ui-audit/release/offline-permit-finalization-fixture.ts) for the exact
`--define` format.

## Checks required when you change this app

```bash
# Templates, copy or public/assets/i18n/*.json changed: checks every locale
bun run test --run src/app/core/i18n

# Duplicate styles: never raise scripts/audit-duplicate-styles.ceiling.json; lower it when the count drops
bun run audit:styles:duplicates

# Service worker or build output changed: the production build wraps ngsw-worker.js
bun run build
```

Never ship Angular's bare `ngsw-worker.js`: `bun run build` wraps it with `service-worker/protected-api-worker.js`
so `/api` and `/hubs` always bypass the cache.

When changing theme or palette tokens, shell chrome, or shared UI-kit styles (not routine feature TypeScript edits),
run the scoped palette UI audits (desktop `1440x900` + phone `360x800`; keep `audit:ui:release` opt-in):

```bash
bun x playwright test --config playwright.config.ts tests/ui-audit/mock/inventory-list.spec.ts tests/ui-audit/mock/new-sale-pos.spec.ts --project=chromium-desktop --project=chromium-mobile --grep '@palette-matrix'
bun x playwright test --config playwright.config.ts tests/ui-audit/mock/inventory-adjustments.spec.ts tests/ui-audit/mock/inventory-batches-list.spec.ts --project=chromium-desktop --project=chromium-mobile --grep '@palette-state'
bun x playwright test --config playwright.config.ts tests/ui-audit/mock/public-pages.spec.ts tests/ui-audit/mock/shell-layout.spec.ts --project=chromium-desktop --project=chromium-mobile --grep '@palette-public|@palette-live'
bun x playwright test --config playwright.config.ts tests/ui-audit/mock/style-coverage.spec.ts --project=chromium-desktop --project=chromium-mobile --grep '@palette-route'
UI_AUDIT_REQUIRE_BASELINE=1 bun x playwright test --config playwright.config.ts tests/ui-audit/login-page.spec.ts tests/ui-audit/mock/inventory-list.spec.ts tests/ui-audit/mock/new-sale-pos.spec.ts --project=chromium-desktop --project=chromium-mobile --grep '@ib-default-baseline'
# Same-origin cross-tab palette storage sync (worker fixture builds both apps)
bun x playwright test --config playwright.config.ts --project=chromium-desktop tests/ui-audit/mock/palette-storage-sync.spec.ts
```

## UI audits

Playwright suites under `tests/ui-audit/`. Install the browser once with `bun run audit:ui:setup`.

| Command | Runs |
|---|---|
| `bun run audit:ui:mocked` | Mocked-API screens and print layouts against the dev server. |
| `bun run audit:ui:baseline` | Rewrites the mocked screenshot baselines. Only on purpose. |
| `bun run audit:ui:release` | The production build with service workers on. Build first. Only when explicitly requested. |
| `bun run audit:ui:live` | A smoke run against a real API. Use a private file containing the Retail session from a disposable local sign-in. See `tests/ui-audit/live/live.env.example`. |
| `bun run audit:ui:onboarding` | Guided onboarding and disconnected receipt parity against a fixture merchant API on its own PostgreSQL. Builds a web bundle with a throwaway permit key. Needs Docker and the .NET SDK. |
