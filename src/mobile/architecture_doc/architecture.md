# Native merchant clients

## Ownership and navigation

Android owns a Kotlin and Compose application. iOS and iPadOS use Swift and SwiftUI. The shared inputs are data
contracts, localization, typography and design tokens. No native feature imports the other app's implementation.
Both clients use the merchant API. Licensing decisions, billing roles and shop authorization remain server-owned.

One lifecycle-aware model owns the active task above the adaptive view. A width, posture, keyboard or text-size
change may add or remove supporting material without creating a second model. Keep the narrow layout on the user's
active form. Preserve edits, selection, validation and visible dialogs. Give hardware hinges and system bars
priority over decoration. Navigation, backgrounding and layout changes must never submit a form or mint a
new operation key. Views render state and send events. Services own I/O, storage and retry decisions.

The screen must remain usable when an expanded window narrows, and when a compact window expands and shrinks
again. Test both directions during editing and submission. An actual display transfer, accessibility focus after
a fold, and vendor suspension behavior require hardware verification in addition to simulated resizing.

## Authentication and recovery

- Keep access credentials in memory. The durable credential belongs to one installation and device session.
  Use Android Keystore-backed authenticated encryption outside backups or iOS Keychain items restricted to the
  unlocked device. Never persist passwords or verification codes. A reinstall cannot rely on surviving credentials.
- Write a pending marker before rotating the one-use refresh credential. Coalesce simultaneous refreshes.
  Save a validated successor before publishing the new access token. A lost response or unreadable successor
  requires online sign-in. Never replay the original credential.
- Scope responses to the current sign-in and shop. Reject stale work after logout or a scope change. Keep the
  original user's unresolved operations separate, even when another merchant signs in on that device.
- Hide the workspace as soon as sign-out begins. If credential removal fails, record the local sign-out
  separately and require another cleanup attempt. A replacement token arriving after sign-out must never
  reopen the workspace.
- Sign-in opens Retail's HTTPS page in an Android Custom Tab or an iOS web authentication session. Only the
  Retail API exchanges proof with Sankrav Account. Persist the pending verifier, installation, handle and expiry
  in the encrypted store before launch. Validate the exact HTTPS return, consume locally before the one-use POST
  and ignore unsolicited or duplicate delivery. Never log the URL, proof or callback. For Owner actions restore
  only the same merchant's intent after two-step verification. A session-bound GST lookup must be repeated.
- A definitive access-unavailable response before rotation retains the credential. A lost response stays
  uncertain. Local sign-out queues a revocation digest and expiry and retries on resume or next sign-in.
  After step-up include the replacement Retail session ID so the API can preserve a shared central session.
  A refresh refused for insufficient proof clears the weak session and requires two-step verification on the next launch.

## First shop and trial

A fresh sign-in without shops or strong proof goes directly to guided two-step setup in the system browser.
The continuation reuses the central login and is bound to the same user. Keep only the weak session's revocation
digest and expiry until completion. Never install it or open the wizard on a weak or mismatched return. A new
strong session displaces the previous one without submitting any existing draft. Existing memberships skip this step.

Offer first-shop creation only when the account has no current membership. A shop can commit before its session
switch. Save the pending attempt before submission. On a lost response, expired GST lookup or existing-shop
conflict, inspect memberships before considering further action. Select a recovered shop or ask the owner to
resolve uncertainty. Do not automatically repeat creation, even after refreshing credentials. Adding another
shop remains outside this milestone.

An owner may need to create or select a billing account and explicitly request, grant and accept affiliation.
Affiliation without coverage does not start a trial. Show the merchant's current policy, terms and prospective
end before collecting consent. Save the operation key and exact policy reference before submission. Resolve an
uncertain operation under the same user and shop. Reuse the original acceptance only where the API permits it.
A changed policy needs new consent. Confirm the active term and applied entitlement separately before reporting
an active trial. Treat unknown outcomes conservatively.

An applied trial operation settles the historical request. Use the current verified term to decide workspace
access, including when paid coverage has replaced the trial. Evaluate the ability to trade separately, against
fresh authority for the selected shop. An active term alone cannot grant permission to trade.

## Business drafts and interrupted saves

Keep editable business drafts in device-protected storage, separate from credentials. Restore only for the same
user, shop and authorized role. Revalidate lookup evidence after a session change. Scope a first-shop draft to the
user until a shop exists. Never restore a draft by submitting it.

Before creating a customer or supplier, persist the draft as pending. A missing reply may follow a successful
commit. Preserve the pending record through restarts and prevent automatic retries or unrelated edits from
overwriting it. Show the matching directory pages and let the merchant confirm the result or explicitly return to
editing after checking the last page. A directory search cannot guarantee uniqueness across devices. Only the
merchant service can provide that guarantee.

Product creation follows the same rule in a separate, shop-scoped draft. Load the selected shop’s sales GST
mode before enabling save. A lost reply opens the catalogue filtered by the submitted barcode across all
statuses. The merchant can confirm the matching record or review the draft after checking the last page.
The local transaction identifier protects the pending draft from stale responses. It provides no server-side
replay guarantee. Creating a product does not receive stock.

## Offline boundary

Offline issuance is disabled. The initial implementation checks scaled decimal units and explains restrictions.
Only the reserving owner or manager in the original user, shop and session may be considered for future offline
issuance. Neither a matching role nor a locally remembered session grants permission. Independent staff issuance,
provisioning, signed permit checks, transactional catalogue and lease storage, checkout, PDF sharing and
synchronization remain deferred. Keep the original signed type identifiers and contract bytes when implementing them.

## Identity review

The account menu sends people to Sankrav Account for deletion review. Retail keeps its shop, billing
and legal history. Only the merchant backend can respond to a central ownership review.
