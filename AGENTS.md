# Sankrav Retail — Agent Guide

`CLAUDE.md` and `GEMINI.md` are committed symlinks to this file. Keep it, and every file under `.agents/rules/`, under 12,000 characters (`scripts/agents/check-agent-rules.sh`). Keep it to rules that apply across the repository; project-specific facts live in each project's docs.

## Start Here: Project Docs

Each project owns its `README.md` (commands, local setup, required checks) and `architecture_doc/` (boundaries, invariants, non-obvious traps). Read the row for the project you are changing; open another project's docs only when your change crosses into it.

| Working in | Read |
|---|---|
| `src/backend/sankrav-retail/` (merchant API), `src/backend/tests/sankrav-retail/` | [Setup](src/backend/sankrav-retail/README.md) · [Decisions](src/backend/sankrav-retail/architecture_doc/architecture.md) |
| `src/backend/licensing/`, `src/backend/tests/licensing/`, `src/backend/tests/contracts/licensing/` | [Setup](src/backend/licensing/README.md) · [Decisions](src/backend/licensing/architecture_doc/architecture.md) |
| `src/backend/shared/`, `src/backend/tests/shared/` | [Setup](src/backend/shared/README.md) · [Decisions](src/backend/shared/architecture_doc/architecture.md) |
| `src/backend/barcode-master-api/`, `src/backend/tests/barcode-master-api/` | [Setup](src/backend/barcode-master-api/README.md) · [Decisions](src/backend/barcode-master-api/architecture_doc/architecture.md) |
| `src/backend/hsn-finder-ai/`, `src/backend/tests/hsn-finder-ai/` | [Setup](src/backend/hsn-finder-ai/README.md) · [Decisions](src/backend/hsn-finder-ai/architecture_doc/architecture.md) |
| `src/mobile/` (native Android and iOS) | [Setup](src/mobile/README.md) · [Decisions](src/mobile/architecture_doc/architecture.md) |
| `src/frontend/sankrav-retail/` (merchant web) | [Setup](src/frontend/sankrav-retail/README.md) · [Decisions](src/frontend/sankrav-retail/architecture_doc/architecture.md) |
| `src/frontend/licensing/` (admin web) | [Setup](src/frontend/licensing/README.md) · [Decisions](src/frontend/licensing/architecture_doc/architecture.md) |
| `src/frontend/shared/` (`@sankrav.retail/ui`, `@sankrav.retail/api`) | [Setup](src/frontend/shared/README.md) · [Decisions](src/frontend/shared/architecture_doc/architecture.md) |
| `.tofu/`, `.github/workflows/infra-*.yml` | [Setup](.tofu/README.md) · [Decisions](.tofu/architecture_doc/architecture.md) |

Code is the source of truth. Update a project's `README.md` only when commands or local setup change, and `architecture_doc/` only when an architectural boundary or invariant changes. Do not create a root `architecture_doc/`. Never hardcode software, framework or library versions, and never duplicate route lists, DTO shapes, config defaults or counts retrievable from code.

For cross-service local stack setup, cross-service integration runs, signed-channel key rotation, and operator recovery spanning both backends, read `docs/licensing-rollout.md`.

## Toolchain

- Run .NET commands from `src/backend`. Use `--solution` or `--project` for tests. Update pinned SDK and runtime container images together.
- Use central package versions. Keep Barcode and HSN source and test pins identical and separate from shared versions.
- Use Bun only from `src/frontend`. See [setup and checks](README.md#getting-started).

## CI Scope

When adding a project, test root or shared path, update changed-project detection, its tests and the workflow contract tests together.

## Backend Conventions (Merchant and Licensing)

- Keep domain and application code independent of infrastructure. Use repositories and `IUnitOfWork` for writes and `IEntityTypeConfiguration<T>` for mapping. Avoid data annotations.
- Never run migrations at API startup or edit baseline migrations. Append changes compatible with the running release. Rollbacks leave the schema in place, so defer drops until the running version stops using the data.

## Web Conventions

Never run `bun run audit:ui:release` unless explicitly requested.

## Rules (All Code)

Read and follow `.agents/rules/maintainability.md` and `.agents/rules/review.md` on every code change:

@.agents/rules/maintainability.md
@.agents/rules/review.md

## Security Invariants (Merchant and Licensing)

- Protect tenant and account data with row-level security. Limit policy settings to one statement or transaction so pooled connections cannot leak scope.
- Use redacted logging and safe diagnostics. Never log raw exception messages, tokens, links or DTOs. Never return exception text.
