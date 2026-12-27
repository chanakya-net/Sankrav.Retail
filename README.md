# Sankrav Retail

See the [Sankrav Retail migration plan](docs/sankrav-retail-migration.md) for compatibility and release checks.

[![Build](https://github.com/chanakya-net/Sankrav.Retail/actions/workflows/build.yml/badge.svg?branch=main&event=push)](https://github.com/chanakya-net/Sankrav.Retail/actions/workflows/build.yml)

Multi-shop inventory, GST billing, and licensing platform.

Use the [project guides](AGENTS.md#start-here-project-docs) for component setup and decisions. Follow [licensing operations](docs/licensing-rollout.md) for the shared stack and [cluster releases](deploy/k3s/README.md) for hosted changes.

## Getting started

### Prerequisites

- .NET SDK (`src/backend/global.json`) and `dotnet-ef` CLI matching EF Core in `src/backend/Directory.Packages.props`
- [Bun](https://bun.sh/) (`packageManager` in `src/frontend/package.json`; never `npm` or `yarn`)
- Docker (PostgreSQL, full stack, Testcontainers suites) and OpenSSL (local stack certificates/keys)

Run `python3 eng/bootstrap-packages.py` from the root before .NET restore or Docker builds on a clean checkout
and whenever the [Identity package pins](eng/identity-packages.md) change.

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

## License

GNU Affero General Public License (AGPL-3.0-only). See [LICENSE](LICENSE).

## Identity delivery operations

Use the [verified Identity package set](eng/identity-packages.md) for local testing. Apply the additive ReviewDelivery migration before starting updated workers.
Keep the additive schema during application rollback. Older workers may not respect parking. Pause delivery before rollback and verify pending IDs and due times before resuming.

Signal and review submissions can return 429 or 503. Keep the same ID and payload, observe Retry-After and leave protected operations pending. Credential refusals can be transient. Investigate repeated 401 or 403 responses before retrying. Twelve unsuccessful background attempts park the work.

1. Run `psql -X -f eng/check-identity-retries.sql` each minute against the product database under a read-only monitoring role. Route nonzero exits to the product on-call.
2. Inspect `account_signals` for `failed AND background_attempts>=12` with a restricted operator connection. Record the incident and intended item. Check credentials, registration and capacity. Reconcile uncertain commits and respect the last server delay.
3. After repair, run `psql -X -v signal_id=UUID -f eng/resume-identity-signal.sql` under the maintenance role. Check the exit status. The script captures the matching ID internally. Verify a committed receipt and no pending duplicates. Never mark the work committed manually.

For a parked deletion review, confirm the case is open and resolve any 409 conflict before resuming. Pass `issuer`, `case_id` and `revision` with `psql -v` to `eng/resume-identity-review.sql`. Check for a revised decision if ownership changed.
