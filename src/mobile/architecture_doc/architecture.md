# Native merchant clients

## Ownership and navigation

The merchant API owns licensing, billing roles and shop authorization. Keep one active task across
display, posture, keyboard and text-size changes. Preserve edits, selection, validation and dialogs.
Navigation and layout changes must never trigger submission or create a new operation.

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
- Use the system browser. Only Retail may exchange proof with Sankrav Account. Bind the verified HTTPS
  return to the initiating installation and unexpired attempt. Consume it once. Reject unsolicited or
  repeated returns. Never log credentials, URLs, proofs, personal data or request bodies.
- Distinguish confirmed unavailability before rotation from an uncertain outcome. Retry outstanding revocation
  after local sign-out. Protect the replacement session during step-up. A weak session cannot grant owner access.

## First shop and trial

Require guided two-step setup for a new shopless account without strong proof. Bind continuation to the same
merchant. Reject weak or mismatched returns. Restore intent without submitting the draft. Repeat session-bound
GST lookup after a session change.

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

For products, confirm the shop’s sales GST mode before saving. After an uncertain save check the barcode
across all catalogue statuses. Creating a product does not receive stock.

## Offline boundary

Keep issuance disabled until the [offline release requirements](../PLAN.md#offline-billing-is-a-launch-requirement)
are met. A cached session or role alone cannot grant authority. Preserve signed contract bytes and type identifiers.

## Identity review

The account menu sends people to Sankrav Account for deletion review. Retail keeps its shop, billing
and legal history. Only the merchant backend can respond to a central ownership review.
