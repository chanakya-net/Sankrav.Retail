# Shared Web Workspace Packages

Verify changes in both [Merchant](../sankrav-retail/README.md) and [Admin](../licensing/README.md). Read the [architecture notes](architecture_doc/architecture.md).

Use Bun only. From `src/frontend` run `bun install --frozen-lockfile` and `bun run lint`.

## Verify changes

Run from the repository root.

```bash
(cd src/frontend/sankrav-retail && bun run build && bun run test --watch=false)
(cd src/frontend/licensing && bun run build && bun run test --watch=false)

# Fast workspace dependency/peer boundary check:
(cd src/frontend/sankrav-retail && bun run test --run scripts/tests/web-workspace.spec.ts)

# Required after editing ui/styles/:
(cd src/frontend/sankrav-retail && bun run audit:styles:duplicates)
```
