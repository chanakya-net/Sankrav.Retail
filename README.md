# Sankrav Retail

See the [Sankrav Retail migration plan](docs/sankrav-retail-migration.md) for compatibility and release checks.

[![Build](https://github.com/chanakya-net/Sankrav.Retail/actions/workflows/build.yml/badge.svg?branch=main&event=push)](https://github.com/chanakya-net/Sankrav.Retail/actions/workflows/build.yml)

Multi-shop inventory, GST billing, and licensing platform.

## Projects

| Project | Code | Docs |
|---|---|---|
| Merchant API | `src/backend/sankrav-retail` | [README](src/backend/sankrav-retail/README.md), [architecture](src/backend/sankrav-retail/architecture_doc/architecture.md) |
| Licensing service | `src/backend/licensing` | [README](src/backend/licensing/README.md), [architecture](src/backend/licensing/architecture_doc/architecture.md) |
| Shared backend libraries | `src/backend/shared` | [README](src/backend/shared/README.md), [architecture](src/backend/shared/architecture_doc/architecture.md) |
| Barcode master API | `src/backend/barcode-master-api` | [README](src/backend/barcode-master-api/README.md), [architecture](src/backend/barcode-master-api/architecture_doc/architecture.md) |
| Sankrav Retail GST Info Finder | `src/backend/hsn-finder-ai` | [README](src/backend/hsn-finder-ai/README.md), [architecture](src/backend/hsn-finder-ai/architecture_doc/architecture.md) |
| Native Android and iOS | `src/mobile` | [README](src/mobile/README.md), [architecture](src/mobile/architecture_doc/architecture.md) |
| Merchant web | `src/frontend/sankrav-retail` | [README](src/frontend/sankrav-retail/README.md), [architecture](src/frontend/sankrav-retail/architecture_doc/architecture.md) |
| Admin web | `src/frontend/licensing` | [README](src/frontend/licensing/README.md), [architecture](src/frontend/licensing/architecture_doc/architecture.md) |
| Shared web packages (`@sankrav.retail/ui`, `@sankrav.retail/api`) | `src/frontend/shared` | [README](src/frontend/shared/README.md), [architecture](src/frontend/shared/architecture_doc/architecture.md) |
| Infrastructure (OpenTofu on Azure) | `.tofu` | [README](.tofu/README.md), [architecture](.tofu/architecture_doc/architecture.md) |

Cross-service local stack and signed-channel operations: [docs/licensing-rollout.md](docs/licensing-rollout.md). Coding agent guide: [AGENTS.md](AGENTS.md).

## Getting started

### Prerequisites

- .NET SDK (`src/backend/global.json`) and `dotnet-ef` CLI matching EF Core in `src/backend/Directory.Packages.props`
- [Bun](https://bun.sh/) (`packageManager` in `src/frontend/package.json`; never `npm` or `yarn`)
- Docker (PostgreSQL, full stack, Testcontainers suites) and OpenSSL (local stack certificates/keys)

Run `python3 eng/bootstrap-packages.py` from the root before .NET restore or Docker builds on a clean checkout
and whenever the [Identity package pins](eng/identity-packages.md) change.

### Layout

Build files live with the code they build. Run each tool from its folder.

- `src/backend`: full solution, `global.json`, `NuGet.Config`, shared MSBuild settings. All backend tests, wire contracts and release fixtures are in `src/backend/tests`.
- `src/frontend`: Bun workspace, `bun.lock`, `node_modules`, ESLint and Stylelint configuration. Each app keeps its tests in its own folder.
- `src/docker`: Compose files and the gitignored `.env`. `.dockerignore` stays at the root because every image builds from there.

### Code quality

Run `dotnet build Sankrav.Retail.slnx` in `src/backend` for backend checks. With a Node runtime supported by the merchant app,
run `bun install --frozen-lockfile` and `bun run lint` in `src/frontend` for frontend checks.
Run `bun run audit:quality` in `src/frontend` for a [combined, searchable maintainability report](scripts/quality/README.md#combined-maintainability-report).

### Single app on the host

```bash
(cd src/docker && docker compose up -d)   # PostgreSQL on localhost:5432
```

Follow the project README for the [merchant API](src/backend/sankrav-retail/README.md#build-run-test) or [merchant web](src/frontend/sankrav-retail/README.md#commands).

### Full stack in Docker

```bash
scripts/dev/start-registration-stack.sh                                          # build and start both apps (observe-only default)
SANKRAV_RETAIL_LICENSING_ENFORCEMENT_ENABLED=true scripts/dev/start-registration-stack.sh up -d   # enable licence enforcement locally
scripts/dev/start-registration-stack.sh prepare-owner owner@example.local ref-1  # bootstrap first Sankrav Retail Admin owner on a fresh DB
scripts/dev/start-registration-stack.sh down                                     # stop and keep data (add -v to wipe both databases)
(cd src/docker && docker compose --profile full up -d --build frontend)         # merchant API and web only
```

Generated certificates and keys live in gitignored `.env.registration/`. For a clean reset, run `down -v` and delete `.env.registration/` together so `mfa-key.fingerprint` stays aligned ([docs/licensing-rollout.md](docs/licensing-rollout.md)).

| Service | Default local URL |
|---|---|
| Merchant API / Merchant web | `http://127.0.0.1:5277` / `http://127.0.0.1:4000` |
| Licensing API / Admin web | `http://127.0.0.1:5278` / `http://127.0.0.1:4001` |
| Sankrav Retail GST Info Finder | `http://127.0.0.1:5279` |
| Mailpit / Azurite Blob / PostgreSQL | `http://127.0.0.1:8025` / `http://127.0.0.1:10000` / `localhost:5432` |

## License

GNU Affero General Public License (AGPL-3.0-only). See [LICENSE](LICENSE).

## Identity delivery operations

Use the [verified Identity package set](eng/identity-packages.md) for local testing. Apply the additive ReviewDelivery migration before starting updated workers.
Keep the additive schema during application rollback. Older workers may not respect parking. Pause delivery before rollback and verify pending IDs and due times before resuming.

Signal and review submissions can return 429 or 503. Keep the same ID and payload, observe Retry-After and leave protected operations pending. Credential refusals can be transient. Investigate repeated 401 or 403 responses before retrying. Twelve unsuccessful background attempts park the work.

Run `psql -X -f eng/check-identity-retries.sql` each minute against this product database under a monitoring role with read access. Route nonzero exits to the product on-call. Inspect `account_signals` for `failed AND background_attempts>=12` using a restricted operator connection. Check credentials, product registration and Identity capacity, reconcile any uncertain commit, and respect the last server delay. Record the incident and intended item. After correcting the cause, run `psql -X -v signal_id=UUID -f eng/resume-identity-signal.sql` under the maintenance role. Expect one returned ID. Verify a matching committed receipt and no pending duplicates. Never manually mark the work committed. For a parked deletion review, verify that the case remains open. Pass issuer, case_id and revision using psql -v to eng/resume-identity-review.sql. The next pass recomputes ownership. A changed decision gets a new revision. A 409 requires conflict resolution before resume.
