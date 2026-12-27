# Merchant Web Architecture

## Boundaries and cross-cutting invariants

Use the same-origin merchant API. Never call licensing directly. Treat SignalR as invalidation only.
Allow only Razorpay checkout as an external script and verify payments server-side.

Bind each tab and every stored record to a user and shop. Finish writes before switching, clear
detached state and reject late responses. Before money, stock or commercial changes, persist the exact
payload and operation key. Abort if storage fails. After a lost response, check or retry with the same
key. Never evict unconfirmed work. Print frozen issuance snapshots and calculate with scaled integers.

## Sankrav Account

Verify the HTTPS destination against Retail bootstrap. Keep completion secrets bound to one tab and
attempt. Fail closed if either store is unavailable. If storage is lost during redirect, restart in the
same tab. Never recover by sharing secrets. Strip entry URLs before startup. Installed apps must complete
their own exchange. Never install an app session in the browser.

An invitation grants membership only. Require a fresh sign-in and verify both user and shop on the server
and in the browser. Bind two-step continuation to the original user and attempt. For first-shop setup,
require fresh two-step sign-in after enrolment. Do not issue an intermediate password-only session.

Trust only the configured TLS peer, replace forwarded headers, block private routes and suppress callback
URLs in errors. Exclude Account from offline navigation. If evidence goes stale, pause online access,
preserve drafts and neither extend offline authority nor replay writes. Detach immediately on sign-out
and queue only a one-way revocation digest.

## Offline selling and client authority guards

Require shop enablement, a permit verified against pinned keys, an active invoice lease and a promoted
catalogue snapshot. Only the issuing user may submit. Serialize issuance and replacements under one
shop lock. Refuse issuance without Web Locks. Verify bindings, time and signature before claiming a
number and again before queueing. Never reuse a number after an interrupted claim.

After clock rollback or a stall, require a fresh online permit even after reload. Persist reconnect
backoff before requesting a lease to avoid wasting number ranges after lost responses. Replace authority
only with a complete snapshot and a meaningful deadline extension. Preserve export of undelivered sales
on retired devices.

## Service worker

### Protected API Cache Isolation

Responses from `/api` and `/hubs` belong to the requesting user and shop and must never enter any service worker, browser, or app cache. The wrapped worker enforces this across all open tabs (including older builds), so **never deploy or roll back to bare `ngsw-worker.js`**. In an emergency, serve Angular's `safety-worker.js` *at* `ngsw-worker.js` to clear `ngsw:` caches while preserving IndexedDB drafts and queued offline sales.

### Offline Pack

Reserve offline assets for devices enabled for offline billing. Save drafts before updating and retain
the working pack on failure. Revalidate unhashed files to avoid mixing builds.

### Compressed copies

Never edit the browser directory after compression. Rebuild so compressed assets match the final worker
and manifests. Keep proxied API and hub responses outside web compression.

## Shared Styles

Follow the [shared layer order](../../shared/architecture_doc/architecture.md). Share brightness across
apps but isolate palettes. Preserve default chart series colours and fixed light-paper ink for avatars and print.
