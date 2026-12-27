# Barcode Master API Architecture

Keep service dependencies independent of the other backends. See [setup](../README.md).

## Non-obvious quirks and constraints

- A successful external lookup can return a product that was never saved. Verify persistence before relying on a batch lookup.
- Reconcile each import result even on HTTP success. One database failure can roll back the entire batch.
  Keep raw provider errors out of diagnostics shared with users.
- Keep issuer and API clocks synchronized because tokens have no skew allowance. Verify authentication through
  the deployed HTTP pipeline before granting access.
- Quote mixed-case PostgreSQL identifiers in maintenance SQL. Document why a raw statement is necessary.
