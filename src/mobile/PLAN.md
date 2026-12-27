# Sankrav Retail mobile release plan

Deliver and verify Android and Apple clients together. Keep Kotlin and Compose on Android and Swift and SwiftUI
on iPhone and iPad so each platform controls startup, accessibility and display changes. Accept the cost of two
implementations. Share brand specifications, API contracts, fixtures and expected outcomes.

See the [original plan](https://github.com/chanakya-net/Sankrav.Retail/blob/bf85cc04c838129a436d9ce0abd5c8bc569e8404/src/mobile/PLAN.md) for historical requirements.

## Supported operating systems

Support Android 13 (API 33), iOS 18 and iPadOS 18 onwards. Review minimums annually against merchant usage,
security support and dependencies. **Obtain explicit approval before dropping support**, including an indirect
increase from a dependency or toolchain update. Verify the minimum in each release artifact and run both
the oldest supported and latest stable systems.

## Onboarding

Verify registration, recovery, strong sign-in, GST and non-GST first shops, existing memberships and confirmed
trial coverage against the merchant API. Adding another shop waits for server protection against duplicate
requests. Follow the [recovery rules](architecture_doc/architecture.md) and [acceptance checks](verification/README.md).

Exercise lost refresh responses, interrupted saves, account changes, expired and cancelled browser links and
verification from another device. Test unrelated accounts behind a shared carrier address. Honor retry timing,
show localized guidance and measure false rejections before proposing changes to throttling.

- Test invalid credentials, verification resend, password reset, sign-out, expiry and restart. Offer phone
  login only when available. A browser session alone must never grant access in the app.
- Test GST lookup expiry, permitted manual entry, validation and double taps. Verify exactly one shop and
  active membership after a lost reply or required account recovery.
- Show current trial terms and projected end before owner consent. Distinguish pending, applied, needs review,
  ineligible and denied states. Kill the app during acceptance and verify one acceptance, server dates and
  active entitlement after recovery.

## Offline billing is a launch requirement

Offline issuance remains disabled. The first public release requires online setup, trial activation and provisioning,
then offline invoicing under the same rules as the web client. Explain any restriction to the merchant.

**Open decision on staff access.** Only the owner or manager who reserved the numbers may issue in the same
authorized shop and session. Decide before implementing checkout whether independent cashier access is required.
That expansion needs server authorization and equivalent web and native tests. Verify owner logout, staff login
and owner return in a new session. Never transfer credentials or permits.

**Open decision on selling scope.** Agree coverage for connected sales, tills, tenders, customers and dues,
batches and expiry, discounts, services, returns and cancellations. Document when to refer merchants to the web.
Block sales with missing required evidence.

**Storage decisions.** [SQLite WAL](https://www.sqlite.org/wal.html) permits only one writer. Download and
validate outside the write transaction. Import into an inactive snapshot in short batches, giving checkout
priority between batches. Start invoice writes with [synchronous=FULL](https://www.sqlite.org/pragma.html#pragma_synchronous).
Keep device identity and the number cursor in the same store. Exclude both from backups and device transfers.

### Release tests

- Verify the signed permit, shop, user, session, device, applicable till, trusted time, number range and complete
  catalogue. Block uncertain authority, expiry, tampering, clock rollback and exhausted ranges, including after reboot.
- Check exact quantities, discounts, rounding, business dates and fiscal years against shared examples on both
  platforms. Verify the recovered invoice matches the original.
- Check authority before claiming a number and again before saving. Require durable number consumption, invoice
  and pending upload before showing success. Never reuse an uncertain number. Test power loss separately from
  process termination, disk exhaustion, interrupted lease renewal and two devices at one shop.
- During catalogue replacement, keep checkout responsive on the last complete snapshot. Interrupt import and
  promotion and check that no partial catalogue appears.
- Share a local PDF from the issued invoice. Retry failed rendering or sharing without issuing again. Defer printing.
- After airplane mode, restart and lost acknowledgements, verify one server posting per sale with the original
  identity, amount, date and number. Confirm the queue and reconciliation status. Only the issuer in the correct
  shop may submit. Preserve protected recovery and export across sign-out and device retirement.

### Performance budgets and evidence

Calibrate these provisional targets on optimized builds using the [physical device matrix](verification/README.md#hardware-and-release-checks).
Record launch and input from the first usable screen. Add each journey as it becomes available. Retain failures
and reruns under identical conditions. A repeatable breach of a calibrated budget blocks release. Document
evidence before changing a target. Measure network waits, PDF readiness and sync recovery separately.

Test idle and concurrent imports with reproducible datasets of 10,000, 50,000 and 100,000 products or the largest
supported case. Record accepted counts, limits, batch and customer mix, pending queue depth and cart size.

| Journey | Starting budget on the low-end reference device |
|---|---|
| Cold launch to a usable login or home screen | P90 ≤ 2 seconds, with the primary control ready for input |
| Taps, typing and cart edits | P95 ≤ 100 ms to visible feedback, independent of sync or network |
| Scrolling the catalogue and invoice lists | No frozen frames, and at most 1% slow frames at the display refresh rate |
| Local catalogue search and barcode lookup | P95 ≤ 150 ms from keystroke or scan to displayed results |
| Offline checkout | P95 ≤ 500 ms from confirm to the issued invoice on screen, including both authority checks and every durable write. Time PDF readiness separately. |
| Snapshot download and promotion | Input and checkout stay within their respective budgets during import and promotion |
| Memory | After warm-up, measure retained memory at the same idle point after each group of ten sales through 100 sales. Require no sustained growth beyond baseline variation. Record the peak separately. |
| Download size | Record the optimized per-device download estimate for the empty shell and onboarding build. Set a per-platform byte limit from the first representative build and track deltas on subsequent builds. |

## Upgrades and recovery

Exercise the oldest supported and current client against candidate API changes. Reject unknown authorization
states safely. Keep older formats readable until supported clients and queued invoices no longer need them.

Test each supported migration with drafts, pending consent, active ranges and unsent sales. Interrupt and restart
it with low storage. Check original bytes, identities, number cursor and queue before resuming. Never delete a
store to repair an upgrade. It may hold the only copy of a sale.

Test fresh install, reinstall, backup restore, transfer and missing keys separately. Prevent cloned ranges and
credential reuse. Require online provisioning if device records disagree and preserve authorized recovery.

## Account deletion and privacy

Verify in-app initiation on both platforms and a public Google Play request page. Test owners, staff and accounts
without shops. Distinguish identity erasure from shop and billing closure. Confirm pending invoice recovery,
retention reasons, operator handling and user confirmation. Reconcile disclosures with actual collection.
Exclude personal data, shop identifiers, credentials, invoice content and raw errors from diagnostics.

## Adaptive continuity

Automate both directions of display transfer, rotation, split view and partial folds for every feature.
Switch tasks while expanded. On narrowing, keep the last active task, navigation history, scroll anchor,
selection, errors and dialogs. Restore cursor and accessibility focus where supported. Keep actions reachable
around keyboards, hinges and reserved regions.

Check the login step, GST draft and lookup, trial consent, active search or cart line, selected record and
report filters. Back from a record must restore its filtered list. Fold during submission, suspend or recreate
the app and resume after any required unlock and authentication. Recover the cart and pending uploads without
creating another shop, trial or invoice. Verify both immediate transfer and suspension where configurable
on physical foldables before each release. Record hardware gaps as open checks.

## Other release gates

- Verify active tasks survive resizing in both directions, interrupted operations and suspension on phones,
  tablets, Android foldables and iPhone Duo. Cover both displays, partial folds, keyboard and screen readers.
- Check every merchant palette in light and dark modes, WCAG AA contrast, touch targets, maximum text and
  long translations. Cover Bengali, English, Gujarati, Hindi, Kannada, Malayalam, Marathi, Tamil and Telugu
  from login through receipts. Language changes must preserve shop and unfinished forms.
- Complete [signed artifact checks](README.md#distribution-checks), privacy review, post-trial payment review
  and store testing tracks before distribution.
