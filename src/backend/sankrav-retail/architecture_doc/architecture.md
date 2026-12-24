# Merchant Backend Architecture

Scope: `src/backend/sankrav-retail/`. Commands and local traps: [README](../README.md). Peers: [licensing](../../licensing/architecture_doc/architecture.md), [shared](../../shared/architecture_doc/architecture.md), [merchant web](../../../frontend/sankrav-retail/architecture_doc/architecture.md).

## Boundaries and request gates

- **Service ownership**: Merchant owns shop trading, statutory GST records, and signed offline permits. Licensing owns plans, subscriptions, proration credit, and entitlement state; Merchant only relays checkout quotes and enforces delivered entitlements.
- **Merchant authentication** belongs to Sankrav Account. The merchant API owns the confidential client, protected
  single-use attempts and per-device Retail credentials. A link is keyed by issuer and subject. Verified email
  is a projection, never a linking key. The session carries central evidence and strong proof, while the shop,
  role, offline permit and licence authority remain local. Refresh and re-scope cannot promote a weak session.
  A write that acts as owner of a shop other than the active one asks for the same strong proof (`OwnerProof`).
  The web entry hint can defer session issuance for first-shop setup. Admission links the verified merchant
  under its usual locks and returns the expected user ID for the guided attempt. Billing links and clients
  without the hint keep ordinary admission. The hint cannot grant a role or relax a proof check.
- **Invitation admission** requires a second factor and a resolved single-use handoff. The openid-only
  result grants membership without a session. Only a new user takes the invited address. A linked user's
  profile and live sessions stay unchanged. Ordinary sign-in requires verified email and rechecks the
  expected user and active membership before selecting the joined shop.
- **Registration** can come from mounted files or a Publisher workload. Each request or worker scope
  uses one generation, including its credential source. Browser and staged app proofs cannot cross
  generations. Only successful Retail session issuance queues a smoke report. Local retention continues
  without a registration and durable remote deliveries wait for activation.
- **Central delivery** uses a private listener and a shared stream lock before admission. Event application takes
  an exclusive stream lock. Never make remote calls with a transaction open. Granting first business authority
  waits for protection acknowledgement and an unbroken stream. A stale status outage pauses online access.
  Terminations and signals survive a process restart. Deletion review checks local ownership and a signed
  Licensing ownership read, and sends versioned responses without deleting business data.
- **Pipeline traps**:
  - The PostgreSQL rate-limit filter runs immediately after authentication and *before* model validation so malformed bodies still spend budget; Account sign-in and invitation starts fail closed when the rate-limit store is unavailable.
  - Every endpoint and handler must declare a `LicenceAction` (`LicenceActionClassificationTests`), and only the published Account adapter maps sign-in and private delivery outside MVC (`MerchantBusinessRouteDeclarationTests`). Once `shop_license_states.enforcement_activated_at` is latched on a shop, an immutability trigger keeps enforcement active even if `Licensing:EnforcementEnabled` is turned off.
  - Each batch of a guarded response takes a second connection for its access check. A streamed response must finish every query before it writes (`KeysetPages`), or concurrent downloads exhaust the pool.
- **Signed receivers (`Sankrav.Retail.Api/Internal/`)**: bypass Wolverine and MVC model binding. Actions carry `[AllowAnonymous]`, `[DisableRateLimit]`, and `[LicenceAction(LicenceAction.InternalService)]`, never `[ApiController]` or `[AuditedRead]`, never return `FileResult`, inject only the receivers they call (split controllers otherwise), and bind **zero MVC action parameters** — any bound parameter causes MVC to read a form body before `PrivateIntegrationRequest.ReadAsync` and `MerchantEntitlementTransport.Verify` verify the raw body signature.

## Lock orders and concurrency

All waits use bounded lock budgets (`409` on contention). Revalidate live session, membership, and role against PostgreSQL *before* any idempotency replay (`RecordSaleIdempotencyHasher` replays committed keys before checking `expectedTaxProfileRevision`), read the clock once per operation, and never hold a DB transaction across network or blob I/O.

- **General posting order**: `idempotency key` → `offline device` → `reconciliation case` → `shop licence fence` → `posting periods` (chronological ascending across void/original or financial/carry-forward months) → `GST return periods` (always *after* `posting_periods`: `FOR SHARE` on postings/reopens, `FOR UPDATE` on prepare/file) → `feature fences` → `customer or supplier` → `sales and receipts` → `invoice/credit-note sequence` (after sale lock, before batch locks) → `store credit notes` → `stock totals` → `batches`.
- **Sale, offline lease/permit, tax-profile, and GST catalogue-approval order**: `idempotency/device` → `licenceFence (shared)` → `users (FOR SHARE/UPDATE)` → `shops (FOR SHARE/UPDATE)` → `postingPeriod` → `expiryFence` → `till` → `customer` → `invoice_sequences (FOR UPDATE)` → `stock`.
- **Supplier bills and purchase returns order**: `financial operation key` → `licence fence` → `posting month` → `supplier` → `bill rows (ID order)` → `receipt lots (ID order)` → `supplier return row` (on credit acceptance) → `cross-origin supplier document lock`.
- **GSTR-2B reconciliation order**: `operation key` → `licence fence` → `covering GSTR-3B return row` → `current import` → `reconciliation cases` (apply ID-ordered `LIMIT` in SQL *before* `FOR UPDATE` so rows outside the batch stay unlocked).
- **Member-seat admission order**: `licenceFence` → `users (ascending, revalidating session)` → `shops (FOR UPDATE)` → `invitation` → `membership`.

## Persistence and ledger invariants

- **Immutable recorded facts**: posted documents and ledger rows are never edited in place; voids, returns, reversals, and adjustments append dated compensating facts so closed periods and historical `SaleItem` margins never mutate.
- **Sale return credits** default to the original invoice’s remaining due. An explicit override can reduce the customer’s total due in the same shop. Apply it to the original invoice first, then the oldest open invoices. Store that split on the return so payments use the same outstanding balances and voiding the return releases the exact credits. A null split applies only to the original invoice.
- **Manifests & RLS exclusions**: every table, trigger, and SQL function must be classified in tenant, audit, and `SchemaPolicy/` manifests ([maintainability §4](../../../../.agents/rules/maintainability.md); signed licensing/billing tables use `SignedServiceData`, including `ExcludeFromMigrations()` records). Exempt tables carrying a `shop_id` column must also be added to the exclusion lists in `scripts/db/verify-tenant-policies.sql` and `scripts/db/bootstrap-environment-databases.sql`.
- **Interceptor & write-fence traps** ([shared PostgreSQL persistence](../../shared/architecture_doc/architecture.md#postgresql-persistence)):
  - `ApplicationDbContext` scans tracked entities once before audit capture when automatic change detection is enabled. Until the save finishes, use EF entry APIs for property changes and explicitly add or remove entities. EF can miss plain property assignments in save interceptors. The context restores the caller's setting before commit and event publication.
  - `ApplicationDbContext` must register `RowLockCommandInterceptor.Instance` **before** `TenantContextCommandInterceptor` so autocommit lock queries fail before `set_config` prefixes them.
  - No-op payment allocation updates deliberately execute writes to advance `xmin` and fence stale readers; `SELECT ... FOR UPDATE` cannot replace that write fence.
  - Background workers enter shops explicitly via `ITenantWriteScope` and single-use `IWorkerSessionScope`. Never mutate batch quarantine directly in SQL (no trigger guards it, only `BatchDispositionService`).

## Offline selling

Offline invoices have already been handed to customers: every sync submission is persisted verbatim before posting, never rewritten, redated, or renumbered, and routed to reconciliation cases when unpostable. Online and offline leases draw from the same `invoice_sequences` row.

`offline_expiry_evidence` is never updated and is deleted by `OfflineExpiryEvidenceRetention` once its retention period ends, except rows an unresolved case or an unposted submission still names. A sale that first arrives after that can no longer be verified, so it is held for review and cannot be posted.

## Audit trail traps

- **Fail-closed `FileResult` gate**: every controller action returning a file must carry `[AuditedRead]` or `[NotAuditedRead("reason")]` (Roslyn-enforced; unmarked actions or audit write failures dispose the stream and return `503 Audit.RecordingUnavailable`).
- **Cross-shop access audits**: cross-shop identity mutations (members, invitations) must call `ITenantWriteScope.EnterAsync(targetShopId)` before saving so RLS permits inserting `AuditCategory.Access` events into the target shop's `audit_outbox`.
- **Blob-authoritative shipping**: `AuditShipperWorker` retains `audit_outbox` rows **only** when immutable WORM Blob append fails; daily Azure Table index failures are skipped and rebuilt from Blob archives (`audit-rebuild-table` CLI or `POST /api/audit/tables/rebuild`).

## Known limitations and single-replica state

- **Single time zone (`Asia/Kolkata`) trap**: postings derive fiscal year from the shop's business date (`FiscalYear.ForBusinessDate`), whereas offline lease reservation, issue-time checks, and licence-history checks derive it from the IST instant (`FiscalYear.ForDate`). Both agree only while IST is the sole shop time zone — migrate them together before supporting another time zone.
- **Single-replica assumptions**: SignalR hubs carry ID-only invalidations with no backplane, and shop-creation GSTIN lookup snapshots cache in single-replica process memory for 20 minutes before committing to `shop_gst_lookup_snapshots`.
- **API-only posting periods**: closing and reopening months (`/api/posting-periods`) has no web UI.

## Parallel integration test rules

Tests run in parallel against per-test PostgreSQL databases. Every test class must: connect only via its own `ApiWebApplicationFactory` or `fixture.AcquireDatabaseAsync()`; use unique names for cluster-wide objects (databases, roles); filter `pg_stat_activity` by `current_database()` or backend `pid`; join `[Collection(SerialIntegrationTestGroup.Name)]` when observing process-wide state or short wall-clock windows; and enable `productionLockBudgets: true` only when testing lock-timeout contention.
