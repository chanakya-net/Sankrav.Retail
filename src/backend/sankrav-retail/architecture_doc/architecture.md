# Merchant Backend Architecture

Scope: `src/backend/sankrav-retail/`. Commands and local traps: [README](../README.md). Peers: [licensing](../../licensing/architecture_doc/architecture.md), [shared](../../shared/architecture_doc/architecture.md), [merchant web](../../../frontend/sankrav-retail/architecture_doc/architecture.md).

## Boundaries and request gates

The merchant owns statutory records and offline permits. Licensing owns plans, subscriptions and credits.
Authenticate through Sankrav Account. Link by issuer and subject because verified email can move between
people. Keep shop authority local. Refresh, shop switches and onboarding hints must never upgrade weak
proof. Require strong owner evidence even when acting outside the active shop.

An invitation requires MFA and a single-use handoff. Grant membership without issuing a session or
overwriting an existing user's profile. Recheck the intended user and membership on ordinary verified
sign-in. Keep a single credential generation per attempt. Confirm activation only after real session issuance.

Take a shared issuer stream lock before admission and an exclusive lock for event application. Require
a contiguous stream and confirmed history protection before granting first business authority. Preserve
pending signals and terminations across restarts. Check both local and signed Licensing ownership evidence
before deletion review. Preserve business history.

Charge rate budgets before validating malformed requests. Require raw signature verification before MVC
can bind form data. Finish each streaming query before writing because access checks need a second pooled
connection and concurrent downloads can exhaust the pool.

## Lock orders and concurrency

Bound waits and read the clock once. Revalidate live session, membership and role before replay. Replay a
committed sale key before checking a changed tax profile. Never hold transactions across network or blob I/O.

Read the current lock order from the code before adding or moving a lock. Each operation takes its locks in its top-level
method. Start from `RecordSaleCommandHandler`, `ISaleReturnMutationCoordinator`, `ResolveReconciliationCaseCommandHandler`,
`OfflineLicencePermitIssuer`, `GstReturnTransitionRunner`, `SupplierReceiptWriteLock`, `TakeGstr2bCaseActionCommandHandler`
and `UpdateShopMembershipCommandHandler`.
These rules hold across operations and prevent deadlocks between them:

- Take the operation, device and case locks before the licence fence, and the licence fence before any business row.
- Lock posting months in ascending order, and GST return periods only after them.
- Lock the customer or supplier before its documents and before any stock or batch row.
- Lock several rows of one kind in a fixed order, and limit a batch in SQL before `FOR UPDATE` so other rows stay unlocked.

## Persistence and ledger invariants

- **Immutable recorded facts**: posted documents and ledger rows are never edited in place; voids, returns, reversals, and adjustments append dated compensating facts so closed periods and historical `SaleItem` margins never mutate.
- **Sale return credits**: store on the return how its credit was split across invoices, so payments use the same outstanding
  balances and voiding the return releases the exact credits.
- Classify tables, functions and triggers in tenant, audit and schema policy manifests. For exempt shop tables,
  update both `scripts/db/verify-tenant-policies.sql` and `scripts/db/bootstrap-environment-databases.sql`.
- Follow [shared PostgreSQL persistence](../../shared/architecture_doc/architecture.md#postgresql-persistence).
  After audit capture starts, use EF entry APIs and explicit adds or removals because plain assignments can go unnoticed.
- Preserve no-op payment allocation writes. They advance `xmin` to fence stale readers. Row locks alone cannot.
- Scope background writes to one shop and one worker session. Direct SQL bypasses batch quarantine safeguards.

## Offline selling

Customers already hold their invoices. Save every submission unchanged before posting. Never rewrite dates,
numbers or contents. Share the online numbering sequence and reconcile unpostable sales. Retain immutable expiry
evidence while an unresolved case or unposted submission references it. Hold late submissions for review if
their evidence has expired.

## Audit trail traps

Decide explicitly which file reads require an audit. Fail closed if recording fails. Enter the target shop
before writing a cross-shop access audit so RLS admits it. Immutable blob archives are authoritative.
Retain pending entries on archive failure and [rebuild missing indexes](../README.md#build-run-test) from blobs.

## Known limitations and single-replica state

Fiscal years based on business dates agree with lease, issue-time and licence checks only while all shops
use India time. Migrate these calculations together before adding time zones.

Before adding replicas, provide a SignalR backplane and share pending GSTIN snapshots across instances.
Otherwise a shop creation can lose evidence after a restart or a change of replica.

## Parallel integration test rules

Isolate databases and cluster-wide names. Filter activity by current database or backend PID.
Serialize process-wide and timing-sensitive tests. Enable production lock budgets only for contention tests.
