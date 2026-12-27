# Shared backend boundaries

Keep shared code independent of both products. Neither domain should depend on host infrastructure.
Preserve stored credential formats in both databases. See the [consumer checks](../README.md).

### PostgreSQL persistence

- Use one row-lock interceptor instance to preserve EF's service-provider cache. Register it before
  any SQL prefixing so an invalid lock cannot escape transaction checks.
- Lock before editing. Reloading a tracked row discards pending edits and refreshes its version.
- Keep tenant settings, advisory locks and lock budgets inside explicit transactions to avoid state
  leaking through pooled connections. The operation owns savepoints and rollback.
- Isolate statement-only inserts so unrelated tracked changes and audits stay pending. Never widen
  insert-only privileges to support `RETURNING`. Supply known defaults or justify a raw insert.

### Wolverine registration

Pass the application assembly explicitly. In-process hosts can otherwise inherit the first caller's
cached assembly. Generate handlers before publishing outside Development.

## Security invariants

Redact before every logging and tracing exporter. Keep credentials, personal data, SQL parameters and
exception details out of error responses and diagnostics. Log route templates only.

Verify the original signed bytes before binding. Pin purpose, method, path, digest and clock window.
Reject retired or cross-purpose keys. Keep local PEM keys and loopback HTTP out of deployed environments.
