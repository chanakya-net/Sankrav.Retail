# Merchant Web

For shared styles see the [workspace guide](../shared/README.md). Read the [architecture notes](architecture_doc/architecture.md).

Use Bun only. From `src/frontend` run `bun install --frozen-lockfile` and `bun run lint`.

## Commands

Run from `src/frontend/sankrav-retail`.

```bash
bun install
bun run start
bun run build
bun run serve
bun run test --watch=false
bun run test --run 'path-fragment'  # replace with part of a test path
```

## Configuration

Use the [local Account stack](../../backend/sankrav-retail/README.md) for sign-in. Account requires
a registered HTTPS origin and host-only cookies. Use the development server for mocked journeys.

Set `API_ORIGIN` for same-origin proxying. For hosted deployments pair `PUBLIC_ORIGIN` with
`TRUSTED_EDGE` restricted to ingress IPs or dedicated private CIDRs. On Azure Dev configure
`RECEIVER_ORIGIN` and `RECEIVER_TARGET` together on a separate delivery host.

For verified links supply the signed `ANDROID_PACKAGE` and comma-separated, colon-delimited
SHA-256 fingerprints in `ANDROID_CERT_SHA256`. Set `APPLE_APP_ID` to the team ID, a period and the signed bundle ID.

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

Follow [Protected API Cache Isolation](architecture_doc/architecture.md#protected-api-cache-isolation).
For theme, palette, shell or shared kit changes run these scoped audits.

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

Install Chromium with `bun run audit:ui:setup`. Use `bun run audit:ui:mocked` for routine checks.
Run `bun run audit:ui:baseline` only to replace baselines intentionally. Build first and run
`bun run audit:ui:release` only on explicit request.

For `bun run audit:ui:live` keep a disposable local Retail session in a private file following
[the example](tests/ui-audit/live/live.env.example). For `bun run audit:ui:onboarding` install Docker and the .NET SDK.
