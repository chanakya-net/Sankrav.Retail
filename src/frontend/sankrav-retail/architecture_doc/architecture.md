# Merchant Web Architecture

Scope: `src/frontend/sankrav-retail/`. Commands and required checks: [README](../README.md). Peers: [merchant API](../../../backend/sankrav-retail/architecture_doc/architecture.md) and [shared web packages](../../shared/architecture_doc/architecture.md).

## Boundaries and cross-cutting invariants

- **Single upstream**: calls only the same-origin merchant API (`/api`, `/hubs` invalidation-only SignalR) — never licensing directly. Razorpay checkout is the sole external script, verified server-side.
- **One owner per tab (`ShopContextService`)**: a tab belongs to one `(userId, shopId)` epoch. Hold `beginMutation()` across writes that must settle before switching, clear non-NgRx service state in `onDetach` hooks, include `(userId, shopId)` in every IndexedDB key, and drop responses arriving for a prior epoch.
- **Pre-send IndexedDB persistence (`FinancialActionDraftStore`)**: money, stock, and commercial mutations persist their `operationKey` and exact payload before sending (aborting if storage fails). Lost responses stay uncertain until checked or retried with the *same* operation key (never mint a new key for the same intent), and unconfirmed records are never evicted by cache cleanup.
- **Frozen printouts & exact arithmetic**: standalone print views render strictly from frozen issuance snapshots (never live shop/party records). Amounts and quantities use exact scaled integer arithmetic, never binary floating point.

## Sankrav Account

The browser redirects to Sankrav Account only after checking the returned address against the HTTPS origin from
Retail bootstrap. Retail handles the code exchange. A per-tab secret binds the final result to one sign-in.
Only the AES-GCM envelope, random handle and IV cross navigation in session storage. A non-exportable
key in IndexedDB is spent atomically on completion. Expired attempts cannot be decrypted by the client
flow, and the next sign-in removes orphaned keys. If either store is unavailable the attempt fails closed.
Join and app entries are scrubbed before Angular starts. An invitation only grants membership. The browser
starts an ordinary sign-in with a new tab secret, sealing the joined user and shop IDs into that attempt.
The API checks both IDs against the signed-in account and its current memberships before issuing a session.
The browser also checks the returned user and active shop before installing it. An installed app must exchange its own code and
verifier, and the browser never installs an app session. If installed web app storage is lost across a redirect,
restart in the same browser tab. Never move completion secrets to shared storage to recover that attempt.

The web server accepts the public host only from the configured TLS peer. It replaces forwarded headers,
preserves that host at the API, blocks private routes and suppresses callback URLs on upstream errors.
Account pages bypass offline navigation. A stale-evidence outage pauses online access without discarding
drafts, renewing offline authority or replaying mutations. Sign-out immediately detaches the shop and
queues only a one-way revocation digest. Two-step continuation is bound to the original user and attempt.
For first-shop entry the API links a new account without issuing an intermediate password-only session.
The browser seals the expected merchant ID into the guided attempt and reuses recent Account proof for setup.
Identity ends the enrolling session and requires fresh sign-in with two-step before the shop form opens.

## Offline selling and client authority guards

Offline sales require an online-enabled shop, a pin-verified signed permit (`IB_OFFLINE_PERMIT_PUBLIC_KEYS`), an active invoice lease, and a promoted catalogue snapshot (`src/backend/tests/contracts/offline-invoice-document-v3.json`), submitted only by the issuing user:

- **Exclusive Web Lock & two-guard cursor claim**: `OfflineSaleFinalizationService` captures tab epoch/user/shop/session synchronously before the first `await` and runs under Web Lock `sankrav-retail:offline-issuance:<shopId>` (shared with lease replacement, permit attachment, and snapshot promotion; missing Web Locks refuses with `INVOICE_UNAVAILABLE`). Guard 1 verifies signature, bindings, and clock before claiming a number; Guard 2 re-verifies before queueing and returns the number on mismatch — whereas a crash-interrupted claim settles with the cursor left advanced so invoice numbers never repeat.
- **IndexedDB clock checkpoint**: stored at `clock::<shopId>::<deviceId>::<userId>` once a bound permit verifies within 5 minutes of signed server time. A `> 5,000 ms` backward wall-clock drop (`WallClockMovedBack`) or wall-vs-monotonic stall (`WallClockStalled`) latches across reloads until cleared by a fresher online verified permit.
- **Pre-persisted reconnect backoff**: automatic reconnect lease refresh persists a `30 min → 12 h` backoff *before* requesting a reservation so reloads after lost responses cannot burn number ranges, and swaps lease/permit/clock only after the candidate snapshot completes with >= 24 h of achievable deadline gain. Undelivered offline sales remain exportable on retired devices.

## Service worker

### Protected API Cache Isolation

Responses from `/api` and `/hubs` belong to the requesting user and shop and must never enter any service worker, browser, or app cache. The wrapped worker enforces this across all open tabs (including older builds), so **never deploy or roll back to bare `ngsw-worker.js`**. In an emergency, serve Angular's `safety-worker.js` *at* `ngsw-worker.js` to clear `ngsw:` caches while preserving IndexedDB drafts and queued offline sales.

### Offline Pack

Only devices with offline billing enabled download and retain the asset pack (applying updates only after drafts save, without discarding an existing pack on failure). Hashed bundles cache for one year; unhashed files (`index.html`, worker scripts/manifests, and `assets/**` translations) are served and fetched `no-cache` (`src/server-cache-policy.ts`).

### Compressed copies

The build writes Brotli and gzip copies of its text files beside the browser folder, and the web server picks one by `Accept-Encoding` (`src/server-compression.ts`). They are made last, after the worker and manifests are final; changing the browser folder afterwards serves stale copies. Proxied `/api` and `/hubs` answers are never compressed by the web server.

## Shared Styles

Kit styles follow the [shared cascade layer contract](../../shared/architecture_doc/architecture.md) via `UiKitStylesComponent` and `AuthKitStylesComponent`. `IB_THEME_APP_ID = 'merchant'` isolates palette storage (`sankrav-retail.merchant.palette.v1`) from Sankrav Retail Admin while sharing brightness mode (`sankrav-retail.theme.v1`) and restoring theme pre-paint via `ib-theme-startup.v1.js`. Open Chart.js canvases recolour live while keeping `ib-default` series colours; avatars, `@media print`, and document printouts always keep fixed light-paper ink.
