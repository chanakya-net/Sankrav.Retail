# Admin Web (Sankrav Retail Admin)

For local services follow the [licensing rollout](../../../docs/licensing-rollout.md). Read the [architecture notes](architecture_doc/architecture.md).

Use Bun only. From `src/frontend` run `bun install --frozen-lockfile` and `bun run lint`.

## Commands

Run from `src/frontend/licensing`. The development server has no API proxy.

```bash
bun run start
bun run build
bun run test --watch=false
bun run audit:release
```

Run the proxy checks from the repository root.

```bash
node --test src/frontend/licensing/tests/server.test.mjs
```

## Production runtime (`server.mjs`)

Set `API_ORIGIN` to the bare HTTP(S) [licensing API](../../backend/licensing/README.md) origin.
Exclude credentials, paths and queries. Behind private ingress set `ADMIN_PUBLIC_ORIGIN` to enforce the public host.
