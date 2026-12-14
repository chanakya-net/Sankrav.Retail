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

- .NET SDK (`global.json`) and `dotnet-ef` CLI matching EF Core in `Directory.Packages.props`
- [Bun](https://bun.sh/) (`packageManager` in root `package.json`; never `npm` or `yarn`)
- Docker (PostgreSQL, full stack, Testcontainers suites) and OpenSSL (local stack certificates/keys)

### Code quality

Run `dotnet build Sankrav.Retail.slnx` for backend checks. With a Node runtime supported by the merchant app,
run `bun install --frozen-lockfile` and `bun run lint` at the repository root for frontend checks.
Run `bun run audit:quality` for a [combined, searchable maintainability report](scripts/quality/README.md#combined-maintainability-report).

### Single app on the host

```bash
docker compose up -d   # PostgreSQL on localhost:5432
```

Follow the project README for the [merchant API](src/backend/sankrav-retail/README.md#build-run-test) or [merchant web](src/frontend/sankrav-retail/README.md#commands).

### Full stack in Docker

```bash
scripts/dev/start-registration-stack.sh                                          # build and start both apps (observe-only default)
INTELIBILL_LICENSING_ENFORCEMENT_ENABLED=true scripts/dev/start-registration-stack.sh up -d   # enable licence enforcement locally
scripts/dev/start-registration-stack.sh prepare-owner owner@example.local ref-1  # bootstrap first Sankrav Retail Admin owner on a fresh DB
scripts/dev/start-registration-stack.sh down                                     # stop and keep data (add -v to wipe both databases)
docker compose --profile full up -d --build frontend                             # merchant API and web only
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
