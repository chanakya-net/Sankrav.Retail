# Merchant Backend (`Sankrav.Retail.Api`)

Multi-shop inventory, GST billing, purchasing, credit, tills, accounting exports, and offline-sale reconciliation API serving the merchant web app ([`src/frontend/sankrav-retail`](../../frontend/sankrav-retail/README.md)).

Design, lock orders, and invariants: [architecture_doc/architecture.md](architecture_doc/architecture.md).

## Build, run, test

Run from the repository root:

```bash
dotnet build src/backend/sankrav-retail/Sankrav.Retail.slnx
dotnet run --project src/backend/sankrav-retail/Sankrav.Retail.Api               # http://localhost:5277

dotnet test --project tests/backend/sankrav-retail/unit/Sankrav.Retail.Domain.Unit.Tests/Sankrav.Retail.Domain.Unit.Tests.csproj
dotnet test --project tests/backend/sankrav-retail/unit/Sankrav.Retail.Application.Unit.Tests/Sankrav.Retail.Application.Unit.Tests.csproj
dotnet test --project tests/backend/sankrav-retail/unit/Sankrav.Retail.Api.Unit.Tests/Sankrav.Retail.Api.Unit.Tests.csproj
scripts/dev/test-integration.sh                                           # Docker required
scripts/dev/test-integration.sh -- --filter-class '*SalesPostingTests'
```

- **Wolverine pre-generated handlers**: in `Production`, the host loads only pre-generated handlers (`TypeLoadMode.Static`) and refuses to start if any handler is missing. `Dockerfile` generates them at image build time; `scripts/dev/test-integration.sh` caches them under `.cache/wolverine-codegen/` and removes them afterwards. To publish outside Docker, run `DOTNET_ENVIRONMENT=Development dotnet run --project src/backend/sankrav-retail/Sankrav.Retail.Api --no-launch-profile -c Release -- codegen write` first (output in `Sankrav.Retail.Api/Internal/Generated/` is gitignored and never committed).
- **Licence action classification gate**: when adding, removing, or reclassifying any endpoint or handler, update `tests/backend/sankrav-retail/integration/Sankrav.Retail.Integration.Tests/licence-action-classification-inventory.tsv` (`LicenceActionClassificationTests`).
- **Audit table rebuild CLI**: replay immutable WORM Blob archives back into daily Azure Tables with `dotnet run --project src/backend/sankrav-retail/Sankrav.Retail.Api -- audit-rebuild-table --from-day yyyy-MM-dd` (optional `--to-day`, `--shop <uuid>`).

## Local configuration traps

Defaults live in `Sankrav.Retail.Api/appsettings.json` and the bound `*Options` classes (`ValidateOnStart`). Put local secrets in gitignored `Sankrav.Retail.Api/appsettings.Development.json`; the `backend` service in root `docker-compose.yml` is the complete working local reference, and full-stack signed licensing channels are wired by `scripts/dev/start-registration-stack.sh` ([docs/licensing-rollout.md](../../../docs/licensing-rollout.md)).

- **Database role & poolers**: `Database:RequireRestrictedRuntimeRole` refuses a schema-owner login outside `Development`; it defaults to `false` in `Development`, so connect as `intelibill_app` locally whenever testing row-level security. Set `Database:MaxAutoPrepare=0` behind a transaction-mode connection pooler without prepared-statement support.
- **Startup refusals outside `Development`/`Testing`**: `RateLimiting:RelaxEndpointPolicies=true`, Azurite `FileStorage:ConnectionString` / `FileStorage:CreateContainerIfNotExists=true`, and `Audit:Provider=Disabled` / `Audit:ConnectionString` / `Audit:CreateIfNotExists=true` all abort startup in deployed environments.
- **One-way licence enforcement**: `Licensing:EnforcementEnabled` (default `false`, omitted from `appsettings*.json`) enables enforcement and records `shop_license_states.enforcement_activated_at` once per shop on projection or sweep; turning it off pauses activation of new shops without unlocking already-enforced shops.

## Migrations

The API never runs migrations at startup. `docker compose --profile full up` applies migrations and runtime grants for the local stack. From the host (`DesignTimeDbContextFactory` reads `Database` from `appsettings.Development.json` or `Database__*` env vars):

```bash
dotnet ef migrations add <Name> \
  --project src/backend/sankrav-retail/Sankrav.Retail.Infrastructure \
  --startup-project src/backend/sankrav-retail/Sankrav.Retail.Api

dotnet ef database update \
  --project src/backend/sankrav-retail/Sankrav.Retail.Infrastructure \
  --startup-project src/backend/sankrav-retail/Sankrav.Retail.Api
```

Deployed environments run migrations from `Dockerfile.migrate` ([Dev release procedure](../../../.tofu/README.md#publish-and-deploy-the-applications)).

## Local Sankrav Account stack

Use a new Compose project for the first run. The credential cutover migration stops if the merchant database contains users.
Never point this stack at an existing customer database. Run the Identity migrations, seed, HTTPS overlay and
`scripts/dev/prepare-retail.py` as described in Identity's `docs/retail-integration.md` first. Keep the handoff
in the script's private directory and trust the local CA only in the development browser.

From the Retail root run

```sh
bash eng/verify-identity.sh
export COMPOSE_PROJECT_NAME=retailsso INTELIBILL_CONTAINER_PREFIX=retailsso RETAIL_ACCOUNT_STACK=1
scripts/dev/start-registration-stack.sh up -d --build
```

Resolve `retail.sankrav.test` and `accounts.sankrav.test` to loopback in the development browser. Open
https://retail.sankrav.test:9443/login. The web proxy preserves the public host and trusts only the configured
HTTPS edge. The receiver has no published port. Supply the signed apps' association values via
`ANDROID_PACKAGE`, `ANDROID_CERT_SHA256` and `APPLE_APP_ID` for verified returns. A command-line API alone cannot
complete browser sign-in.

For deployed environments supply the Account configuration, separate private receiver listener, exact public
and receiver hostnames, a read-only secret directory and a protected, writable key ring shared across replicas.
Use `Account:AdmissionPaused` to pause new admissions during recovery. Restore the recovery epoch separately
from the database. Operators must not bypass verified email or second-factor checks. Recover factors in Sankrav
Account. A rollback after onboarding must preserve business history and repair forward.

On macOS, `scripts/dev/open-retail-local.command` opens Retail and the local Mailpit inbox in an isolated
Brave profile. Set `IDENTITY_CERT_FILE` to the local public Account leaf if the Identity checkout is elsewhere.
The launcher maps the two development names to loopback in this profile and trusts only the two additional
leaf public keys. Use synthetic addresses ending in `@sankrav.test`.

Run the local browser smoke with an isolated Chromium profile and synthetic mail after startup.

```sh
IDENTITY_CERT_FILE=/path/to/Sankrav.Identity/.local-certs/accounts.sankrav.test.pem bun scripts/dev/test-retail-account.mjs
```

Run the same smoke with `RETAIL_TEST_LEGACY_SESSION=1` to exercise a pre-upgrade session. This covers
the real verification refusal and resubmission through the web form. Both modes create synthetic shops.

### Recovery and monitoring

Alert on increases in the Account quarantine and failed invitation counters, sustained event lag, stale
status calls or persistent worker backlogs. A conflicting event or an unrecoverable gap blocks access
and triggers a bounded session sweep. Pause admissions, compare the cursor and stored event IDs with the
provider and resolve the conflict at the source. Confirm the provider can replay the missing range.
After all bound sessions are revoked, use a privileged connection to the merchant database.

```sh
psql -v issuer="$VERIFIED_ISSUER" -v last_good_position="$VERIFIED_CURSOR" -f scripts/dev/recover-account-stream.sql
```

Require one returned row. Check the worker catches up and both flags clear before resuming admissions.
If the stream returns to quarantine, keep admissions paused and restore the missing history. Never
advance the cursor by hand or reactivate old sessions.

### Hosted cutover

Hold the Retail merge until the target has a fresh merchant database, the Account registration,
separate secret mounts and shared key ring, private receiver and public edge. The checked-in hosted
development infrastructure still provisions the previous authentication environment. Do not run a
hosted deployment against it. Validate verified links with the release signing identities before
distributing apps. The local overlay is only for development.
