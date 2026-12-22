# Sankrav Retail — Native mobile implementation plan

**Scope** — Android and iOS, developed and verified together. This plan records the product decisions and the checks required before release. See the [mobile README](README.md) for current implementation and verification commands.

**Current delivery scope** — Implement onboarding through trial confirmation on both platforms. Offline work is limited to the initial access restrictions and exact-unit checks. The owner or manager must reserve and issue in the same session. Detailed selling, PDF handover, synchronization and production release qualification below remain future work.

## Agreed scope

| Decision | Requirement |
|---|---|
| Devices | Support phones, Android tablets, iPads, Android foldables and iPhone Duo from the first screen. Every feature must adapt to its available space and preserve the active task in both directions between displays. |
| Design | Preserve the merchant web palettes, light and dark themes, typefaces and status colours. Generate native themes from web tokens and adapt touch targets, text scaling, controls, navigation and gestures to each platform. |
| Performance | Measure on low-end reference devices from Checkpoint 1 as each journey becomes available. Enforce calibrated budgets before release. |
| Code quality | Enforce mandatory static analysis and tests from the first commit. Keep the combined report optional. |
| Languages | Deliver every user-facing flow in all nine merchant languages, starting with login. |
| Printers | Share the issued invoice as a PDF. Defer system printing, printer SDKs, pairing and hardware tests. |
| Product name | Display **Sankrav Retail** on both platforms. Use the namespace stem `sankrav.retail` with the reverse-domain prefix `com.`. |

### Supported operating systems

These are product support commitments. The build SDK can advance independently of the oldest OS a merchant can use.

| Platform | Minimum installation version | Build and test policy |
|---|---|---|
| Android | Android 13, API level 33 (`minSdk = 33`) | Use the latest stable Android SDK. Start with Android 17, API level 37 for `compileSdk` and `targetSdk`. Test the [target behaviour changes](https://developer.android.com/about/versions/17/behavior-changes-17) when upgrading. |
| iPhone and iPad | iOS 18 and iPadOS 18 (`IPHONEOS_DEPLOYMENT_TARGET = 18.0`) | Use the latest stable Xcode and SDK. For full [iPhone Duo layout support](https://developer.apple.com/iphone-duo/prepare/), build with the iOS 27.1 SDK or later. Guard newer APIs at runtime and keep the supported older devices functional. |

Review the minimums annually against merchant device usage, OS security support and dependency requirements. **Obtain explicit approval before dropping support** for any OS, including when a toolchain or dependency update would raise the minimum indirectly. Pin the selected stable tools in the build configuration for reproducible releases. Check the effective minimums of release artifacts in CI. Test both the minimum and latest stable OS on each platform, with separate foldable coverage on supported hardware.

### Application identifiers

| Setting | Android | iOS and iPadOS |
|---|---|---|
| Display name | Sankrav Retail | Sankrav Retail |
| Production identifier | `applicationId = "com.sankrav.retail"` | `PRODUCT_BUNDLE_IDENTIFIER = com.sankrav.retail` |
| Code organization | Gradle namespace and Kotlin base package `com.sankrav.retail` | Swift module and Xcode target `SankravRetail` |

Use `com.sankrav.retail.dev` and `com.sankrav.retail.staging` for development and staging builds on both platforms. Keep the Android code namespace and Swift module stable across environments. Check identifier availability in the publishing accounts before registration. See [Android application IDs and namespaces](https://developer.android.com/build/configure-app-module) and [Apple bundle identifiers](https://developer.apple.com/documentation/bundleresources/information-property-list/cfbundleidentifier).

## Milestones

**First milestone** — A merchant signs in or registers, completes required verification, creates a GST or non-GST first shop or resumes an existing shop, and sees the confirmed trial status. Password recovery is part of this milestone. Deliver and verify Android and iOS together.

**First public release** — Support offline invoicing under the web rules for eligible users. Initial account setup, trial activation and device provisioning require connectivity. Show whether the signed-in user can issue invoices on this device and explain any restriction. An owner or manager must currently reserve the numbers and issue invoices in that same authorized session. See section 5 for the staff access decision.

## 1. Architecture decision

Use **Kotlin and Jetpack Compose** on Android and **Swift and SwiftUI** on iPhone and iPad. Use platform navigation, input controls, accessibility, lifecycle and performance tools. Share API expectations, language-independent test inputs, expected outcomes and brand specifications. Keep executable code, UI, databases and build systems native to each platform.

| Approach | Advantage | Cost and decision |
|---|---|---|
| Independent native apps | Each team controls startup, layout, accessibility, storage and device integrations directly. | Implement rules twice. Require identical contract tests and review both clients together. Selected for both platforms. |
| Native views and a shared Kotlin core | One implementation of billing and synchronization. | Adds Swift interoperability, packaging and a shared runtime dependency on iOS. Performance neutrality cannot be guaranteed in advance. Exclude from this plan. |
| Shared UI | Fewer screens to implement twice. | Interaction and platform-specific adaptation also depend on the common framework. Exclude from this plan. |

Performance is an acceptance criterion with budgets in section 6. Establish reproducible measurements on real hardware before claiming gains. Equivalent behavior matters more than identical screenshots.

## 2. Repository setup

Use the current monorepo so API changes and both clients can be reviewed against the same fixtures. Start implementation from a clean worktree. Keep local Flutter leftovers outside the new Android build. A clean checkout avoids including them without requiring deletion of untracked work.

Proposed structure, with new directories added only as they acquire code or tests.

```text
src/mobile/
  PLAN.md
  README.md
  architecture_doc/architecture.md
  android/             Gradle wrapper, version catalog, app, native unit and UI tests
  ios/                 Xcode project, shared scheme, app, native unit and UI tests
src/backend/tests/contracts/       existing shared examples plus missing onboarding and recovery cases
scripts/quality/       mobile checks, coverage tests for rules, optional report adapters
.github/               mobile CI, change detection and workflow tests
```

- Begin with one application target per platform and feature folders for authentication, shops and trial. Use small core areas for the API client, session, secure storage and UI primitives. Extract a build module or local Swift package when it protects an actual dependency boundary, such as offline invoice calculations. Avoid a module for every screen.
- A view renders immutable state and sends user actions to a native state owner. Use a ViewModel with StateFlow on Android and an observable, main-actor-isolated model on iOS. Keep navigation in the app. Keep money calculations, persistence, network operations and retry decisions outside views. Inject dependencies at app startup. Use simple functions for pure logic.
- Isolate wire models at the API boundary. Use the merchant API for both clients. The server owns permissions, trial policy and licensing decisions. Check error codes and show localized safe messages. Never trust a device flag to grant access. No direct app connection to the internal licensing service.
- Decode decimal wire values exactly, then convert invoice inputs to the units in the arithmetic contract. For example, ₹47.99 becomes 4,799 paise, quantity 1.333 becomes 1,333 thousandths and 12% becomes 1,200 basis points. Test scale, overflow and round trips back to the original units. Avoid binary floating point throughout. Preserve signed bytes and exact contract identifiers, including the grant type `sankrav-retail-offline-grant+v1` and permit type `sankrav-retail-offline-permit+v1`.
- Start with URLSession on iOS and OkHttp with Retrofit on Android. Validate both decoders against the same success and error fixtures. Prefer a transactional SQLite store for offline sales on each device. Evaluate Room on Android and GRDB on iOS against a small crash-recovery and migration test before locking in dependencies. A key-value store is sufficient for display preferences. Invoice number allocation and durable uploads require transactional storage.
- Keep one refresh operation in flight per session. Cancel or discard late responses when the user, shop or session changes. Keep drafts and issued sales segregated by shop, user and device. Keep refresh credentials in [Apple Keychain](https://developer.apple.com/documentation/security/keychain-services) or encrypted with an [Android Keystore](https://developer.android.com/privacy-and-security/keystore) protected key. Do not store passwords or log tokens, verification links, personal data or request bodies.
- Persist the replacement refresh credential securely before using the new access token. Handle interrupted rotation as specified in section 4. Send a descriptive User-Agent without personal data so merchants can recognize their devices in the session list.
- Pin build tools in their native project configuration, commit dependency locks, wrapper checksums and the shared Xcode scheme. Record the supported release in the mobile README and select it explicitly in the iOS workflow. Separate development, staging and production endpoints, app identifiers and signing. Keep keys and signing assets outside Git. Build a simulator and emulator variant without production credentials.
- Protect source files from broad root `.gitignore` rules. Use narrow exceptions for actual source paths such as `src/mobile/ios/Packages/` and Kotlin packages named `log` or `bin`. Address `report-*` separately under `scripts/quality/` or use a filename such as `mobile-report.mjs`. A clean CI checkout cannot see a source file that Git silently ignored.
- Document bootstrap, supported toolchains, test commands and how to recover common build failures. Add mobile to the root README and AGENTS project table. Keep rules concise and architecture decisions in the mobile project. Preserve the existing web, backend and infrastructure checks.

**Local prerequisites** — Verify Android Studio, the Android SDK, full Xcode and simulator runtimes with clean builds. Select full Xcode if the active developer directory points to Command Line Tools.

### Compatibility across releases

Merchants can keep an older app installed while the API changes. Check the oldest supported client and current client against candidate API responses, including new optional fields, unknown status values and safe errors. Reject unknown authorization states safely. Keep old request formats readable while supported clients or queued invoices still depend on them. Version breaking changes and test upgrades with pending uploads before retiring a format.

## 3. Quality checks from the first commit

Each check must work on a clean checkout without any IDE plugin or global personal configuration. A single documented command per platform should run the same analysis and fast tests locally and in CI. Use the existing Bun-based root workflow for optional orchestration. Keep Gradle and Xcode independently usable.

| Scope | Required on applicable pull requests | Proof that enforcement works |
|---|---|---|
| Android | Kotlin compiler warnings as errors for app code, [Android Lint](https://developer.android.com/studio/write/lint) for platform risks and accessibility, [detekt](https://detekt.dev/docs/rules/complexity/) for complexity and code smells, [ktlint](https://github.com/pinterest/ktlint) for style. Run lint explicitly for relevant variants. | A bad Kotlin example and an Android resource violation fail for the expected rule. |
| iOS | Swift warnings as errors and [complete concurrency checking](https://developer.apple.com/documentation/xcode/build-settings-reference), [SwiftLint](https://github.com/realm/SwiftLint) for safety and complexity, [swift-format](https://github.com/swiftlang/swift-format) for formatting. Assign each overlapping rule to one tool. | A bad Swift example, concurrency violation and formatting regression each fail. |
| Architecture | Check prohibited imports between features, network or database access from views, unlocalized UI text, and literal colours, sizes or fonts outside the theme and native accessibility adapters. Keep server decisions, money calculations and retries out of views. Use dependency boundaries and syntax-aware checks where possible. | A deliberately forbidden dependency fails. List rules requiring human review separately. |
| Security and supply chain | Scan diffs for secrets, review dependency changes and vulnerable packages, validate lockfiles, reject production cleartext exceptions and unsafe logs. Check dependency licences for compatibility with the repository's `AGPL-3.0-only` licence. Review storage, authentication, networking and privacy against [OWASP MASVS](https://mas.owasp.org/MASVS/03-Using_the_MASVS/). | Fixtures with dummy secrets, unsafe logging or insecure production settings fail. Validate session and data isolation at runtime too. |
| Behavior | Native builds, unit tests, contract fixtures, upgrade and recovery tests when storage changes, and automated layout transition tests for every feature on both platforms. | A missing suite, lost edit, wrong active pane or repeated submission fails the relevant check. Record platform results independently. |
| Visual system | Compare generated themes with the [web tokens](../frontend/shared/ui/styles/tokens.css). Check text contrast against WCAG AA, native hit areas and clipping. Run snapshots of affected components and screens on pull requests, then the full matrix in section 6 at each milestone. | A stale theme, undersized target, colour regression or clipped translation fails the relevant check. |
| Repository coverage | Run `git check-ignore --no-index` on representative source, test, resource, configuration and report paths. Also test fake credential paths, local settings and generated outputs. | Fail if source would be ignored or a keystore, `.env`, `local.properties` or build output would become trackable. Never use real secrets as fixtures. |
| Performance | Check Android release optimization and profiles, enforce detected main-thread violations in native tests and track artifact size. Run the applicable physical-device journeys from Checkpoint 1. | A disabled required optimization or a detected blocking operation fails CI. A confirmed breach of a calibrated budget blocks the checkpoint. |

**Match the current maintainability policy.** Start with 140 characters per line, 500 lines per file, 80 per function, six parameters and four levels of control-flow nesting. See [C# analyzer](../../scripts/quality/SourceSizeAnalyzer.cs) and [web limits](../../scripts/quality/scope.mjs). Test boundary values and one over each limit. Swift declaration nesting and control-flow depth differ. Cover gaps with a focused syntax check, and distinguish declarative layout from branching. Never split a coherent transaction to satisfy a length limit.

Include handwritten tests. Exclude generated and third-party output narrowly. No blanket suppression or initial backlog baseline. A local exception needs the specific rule, a reason and review. Detect stale suppressions. Test failing examples in temporary fixtures, outside production targets. Fail if an analyzer crashes, silently skips source, or produces incomplete required output.

**CI scope** — Android on Linux and iOS on macOS. Update the workflow path filters, [change detector](../../.github/scripts/detect-changed-projects.sh), its tests and workflow-contract tests together. Android-only changes select Android. iOS-only changes select iOS. Run transition tests for affected features on each pull request. Changes to navigation, shared UI or state restoration run the full transition suite for the affected platform. Both platforms run on shared mobile changes, relevant merchant API and contract changes, including the licensing trial and permit fixtures. Changes to web tokens or the generator select regeneration and affected native theme checks. Changes to ignore rules select the repository coverage test. Preserve existing backend and web consumers. Test docs-only changes and fallback selection. Use a stable required result that distinguishes an intentional skip from a failed job. Verify branch protection separately.

**Reporting** — Extend the optional [combined maintainability report](../../scripts/quality/README.md) to consume mobile diagnostics when available. Include tool, revision, platform, file, line, rule, severity and suppression reason. Mark missing or stale platform results explicitly. Keep ordinary backend and web checks usable without Xcode. CI passes or fails on the underlying checks independently of the report.

## 4. Delivery sequence and acceptance criteria

Each checkpoint applies to both platforms. Start with the controls needed for login and build the rest when real screens need them. This keeps the first milestone focused and lets actual usage guide reusable components.

| Checkpoint | Work | Evidence before moving on |
|---|---|---|
| 0. Foundation | Configure the approved minimums, stable toolchains, identifiers, CI runners, environments, dependencies, checks, nine locales and generated themes. Document the state ownership and transition rules from section 6 in the mobile architecture guide. Build the first login controls and a test that resizes an active form. Select reference devices and record empty-app size. | Both apps build from a clean checkout. Valid fixtures pass, deliberate violations fail, and existing web and API checks still work. Preview controls across themes. Prove an unfinished edit survives compact to expanded to compact and the reverse. |
| 1. Login first | Build the adaptive login screen, session restoration and safe error states. Add registration, required email or phone verification, resend, forgotten password, reset, logout and expired session handling. | Verify login across all device classes and locales. Both clients sign in with the identifiers the server supports. Test invalid credentials, throttling, expired links, cancellation, app restart and switching accounts using test accounts. Test the browser handoff, lost refresh responses and shared-address throttling below. Offer phone sign-in only when the availability endpoint enables it. Record first usable-login, input and download-size baselines on reference devices. Define the account deletion journey alongside sign-up. |
| 2. First shop | Resolve current access. Resume or select an existing shop when appropriate. For a new merchant handle GST lookup, manual entry allowed by the API, non-GST details, review, save and active shop selection. Add reusable pickers and form controls as needed. | Cover expired GST lookup, validation, recovery-required users, double taps and a response lost after server commit. Never create a second shop simply because the first response timed out. Adding another shop is deferred. |
| 3. Trial | Fetch eligibility, current policy, terms and projected end. Obtain explicit owner acceptance. Persist the operation key and accepted policy reference securely before submission. Recover status for the same user and shop after interruption. | Show pending, applied, needs review, ineligible and access denied states. Verify the active entitlement from the merchant API after application. Test app termination and a lost response. No duplicate acceptances or locally invented trial dates. **This completes the first milestone.** |
| 4. Offline foundation | Confirm supported roles and selling scope before starting. Implement transactional storage, permits, arithmetic, catalogue import, checkout, PDF sharing and sync recovery. | Issue during an import, restart and reconnect. Verify the exact original invoice, one posting after a lost acknowledgement, safe refusal on a user or session change, and reconciliation of a conflict. |
| 5. Release readiness | Complete the agreed selling scope online and offline, accessibility, device support, offline exception handling, recovery, upgrades, privacy, store requirements and signed internal builds. | Repeat the release tests below on representative physical devices. Require real merchant API integration and trial entitlement evidence. Verify deletion, compatibility and migration tests in section 7. Record hardware coverage and any gaps. |

### Two onboarding failures worth designing for

**Shop creation can succeed even if the app loses the response.** The [handler](../../src/backend/sankrav-retail/Sankrav.Retail.Application/Features/Shops/Commands/CreateShop/CreateShopCommandHandler.cs) commits the shop before updating the active session. For a first shop the server already checks for duplicates. With no active shop in the token it checks membership history under the account lock and answers `Shop.SelectExistingShop`. Disable duplicate submission. After a timeout or that code, refresh the shop list and switch to the saved shop. Never resubmit the create request after an uncertain outcome, including after a token refresh. The refreshed token may already be scoped to the new shop, which takes the additional-shop path. A GST lookup is consumed by the successful attempt, so check memberships before treating `Shop.GstLookupExpired` as a reason to start over. This protection covers the first shop only. Adding another shop stays deferred until the API accepts an idempotency key.

**Owner consent and trial activation are separate events.** Follow the [trial service](../../src/frontend/sankrav-retail/src/app/features/billing/trial/shop-trial.service.ts), [consent store](../../src/backend/sankrav-retail/Sankrav.Retail.Infrastructure/Billing/TrialActivationConsentStore.cs) and [trial fixture](../backend/tests/contracts/licensing/shop-trial-v1.json). Reuse the same operation key with the original acceptance on safe retry. A changed policy needs a new preview and explicit consent. Ignore stale responses after a shop change. A pending response must survive restart and remain visibly pending.

### Authentication decisions for Checkpoint 1

Keep the current merchant API security controls. The following tests cover cases where mobile connectivity or a browser handoff interrupts onboarding.

| Decision | Behaviour and reason | Acceptance test |
|---|---|---|
| Refresh recovery | A lost response leaves the outcome unknown. Reusing a consumed credential [ends the session](../../src/backend/sankrav-retail/Sankrav.Retail.Application/Features/Auth/Services/AuthSessionService.cs#L87). Keep [replay protection](https://www.rfc-editor.org/rfc/rfc9700.html#section-4.14.2) and disable automatic retries for rotation. Persist a pending marker before sending. If the successor cannot be confirmed after an interruption, require online sign-in and keep queued invoices protected. | Simulate concurrent calls, a dropped response after commit, a crash before saving the successor, expiry and restart. Never replay the old credential. After sign-in verify the issuing user can recover pending sales. Obtain a fresh permit before any new offline sale in the new session. |
| Email verification and reset | Use the existing [web links](../../src/backend/sankrav-retail/Sankrav.Retail.Infrastructure/Services/Auth/IdentityMailOutbox.cs) for the first milestone. Tell the merchant to finish in the browser, return and sign in. Browser sessions do not establish native sessions. Defer verified App Links and Universal Links until the host associations are deployed. | Test completed, expired and cancelled links, including opening the email on another device. Never log the link or carry browser credentials into the app. |
| Confirmation throttling | Keep the current limits. Mobile carriers can place unrelated merchants behind a shared address. Measure false rejections before changing server policy. | Exercise separate test accounts on a shared address, handle throttling with a localized retry message and honor server retry timing. Review measured issues with the API team before launch. |

## 5. Offline billing is a launch requirement

Start with contract examples and failure tests during bootstrap. Implement the full workflow after onboarding. Treat the [merchant API](../../src/backend/sankrav-retail/architecture_doc/architecture.md) and [web issuance behavior](../../src/frontend/sankrav-retail/architecture_doc/architecture.md) as the compatibility target. Use each operating system's own durable storage and concurrency primitives.

### Who can issue offline

The [reservation handler](../../src/backend/sankrav-retail/Sankrav.Retail.Application/Features/Sales/Commands/ReserveInvoiceLease/ReserveInvoiceLeaseCommandHandler.cs#L47) requires an owner or manager. The [permit issuer](../../src/backend/sankrav-retail/Sankrav.Retail.Application/Common/Licensing/Offline/OfflineLicencePermitIssuer.Issue.cs#L107) binds the grant to that user and session. The [web client](../frontend/sankrav-retail/src/app/features/sales/services/offline-licence-permit.service.ts#L97) checks both before allowing use.

Use that policy as the launch baseline. A manager provisioning a device does not authorize a different cashier to issue offline. Before Checkpoint 4, confirm whether independent staff issuance is required. If it is, design and test server authorization and equivalent web and mobile checks first. Never share credentials or transfer a permit between sessions. Test an owner signing out, a staff member signing in on the same device and the original owner returning in a new session.

### Issuance and recovery

1. **Provision online.** Check shop eligibility, user, session, device, till where applicable, signed permit, server time, available invoice number range and a complete catalogue snapshot. Verify signatures using provisioned public keys. Stage the next snapshot and swap it only when valid. Preserve the current usable set on an interrupted download.
2. **Keep the calculations identical.** Follow the contract's exact units, scale, discount allocation, rounding order, business date and fiscal year. Avoid binary floating point for money. Test overflow and quantity limits. The locally presented document must match the one recovered after synchronization.
3. **Issue once.** Serialize issuance with lease and snapshot changes. Revalidate authority before claiming a number and before saving the final record. Persist the original payload, stable sale identity, number consumption and pending upload durably before showing the issued invoice. Follow the existing distinction between safe claim release and an uncertain crash. Never reuse a number with an uncertain outcome.
4. **Recover safely.** Persist clock checks, reservation retry delays and pending sales across restarts. Block new issuance when eligibility, time or lease validity is uncertain. Keep recovery and export available for undelivered invoices. Do not erase them at logout or expose them to the next cashier. Prevent backup restoration from cloning an active number range. Keep the device identity in the same store as the number cursor and exclude both from backup and device transfer. If local records, credentials and protected keys disagree after reinstall or transfer, block issuance and require online provisioning for a new device. Preserve recoverable data separately. Apply the web clock checks across reboots because the monotonic clock starts again at boot.
5. **Reconnect.** Resume on foreground, connectivity recovery and manual sync. Background execution is opportunistic. Only the issuing user submits the original item under the correct shop. Retry the same identity after a timeout. Show pending, synchronized and reconciliation states. Never silently change amounts, dates or numbers. Keep a safe recovery route for a retired device.

### Storage and checkout under load

[SQLite WAL](https://www.sqlite.org/wal.html) permits concurrent reads but only one writer. A catalogue download held in one write transaction can delay an invoice even when it writes to separate tables.

- Download and validate outside the write transaction. Import into an inactive snapshot generation in short, independently committed batches. Give checkout priority between batches. Readers keep using the last complete snapshot.
- Verify completeness and current authority before switching the active generation in one short transaction coordinated with issuance. Revalidate the snapshot identity during checkout. A failed or cancelled import leaves the active generation intact. Remove obsolete rows in bounded background batches.
- Keep number consumption, the immutable issued invoice and the pending sync record consistent across crashes. Require a durable commit before showing success. Start with [SQLite synchronous FULL](https://www.sqlite.org/pragma.html#pragma_synchronous) for WAL connections writing invoice state. Verify effective settings and power-loss behaviour on both platforms. A process kill alone does not prove power-loss durability.
- Test checkout during an import, termination mid-batch, disk exhaustion and interruption around promotion. Check the latency budget, absence of partial catalogue reads, uniqueness of invoice numbers and recoverability of every issued sale.

**First-release selling scope** — The offline submission already carries till, tender, expiry evidence, licence evidence, discount rule, service line and frozen receipt fields ([sync endpoint](../../src/backend/sankrav-retail/Sankrav.Retail.Api/Controllers/SalesController.Offline.cs)). Before Checkpoint 4, list what the first release includes from the following flows. Cover online invoicing while connected, tills and till sessions, tender lines, customers and dues, batches and expiry, discount rules, services, returns and cancellations. Document how to represent unsupported fields under the API contract and when to refer the merchant to the web. Block a sale if required evidence is unavailable.

**Invoice handover** — Generate a light PDF locally from the durable invoice and share it through the system share sheet. Report the document as ready only once it can be shared. If rendering or sharing fails, retry from the issued record so the customer never gets a second invoice number. Defer all printing, including direct system print actions.

**Existing test inputs** — Reuse the [permit vectors](../backend/tests/contracts/licensing/offline-permit-v1.json), [delivery examples](../backend/tests/contracts/licensing/offline-permit-delivery-v1.json), [quantity rules](../backend/tests/contracts/quantity-units-v1.json), [arithmetic cases](../backend/tests/contracts/offline-invoice-arithmetic-v1.json), [extended corpus](../backend/tests/contracts/offline-invoice-arithmetic-v1-corpus.json) and [invoice documents](../backend/tests/contracts/offline-invoice-document-v3.json). Add common examples for uncovered shop and trial interruptions. Require both apps to consume the same files, and fail if any required case is silently dropped.

**Release tests** — Airplane mode, app kill around each durable write, disk full, device reboot, clock rollback, expired or tampered permit, exhausted number range, two devices at one shop, interrupted lease renewal, session change, shop switch, failed upgrade, repeated sync, lost acknowledgement, lost refresh response, reinstall with surviving credentials, missing encryption keys, backup restore, device transfer and reconciliation. Verify the server posting count, original invoice and on-device queue after each scenario.

## 6. Adaptive UI and application continuity

**Every feature must support both directions of a fold.** Opening the device can reveal related information beside the current task. Closing it keeps the pane the merchant was using. Back returns to the prior task with its selection and scroll position intact. The same rules apply when a tablet window narrows or expands.

### Layout by task

| Task | Compact or outer display | Expanded or inner display | What stays active when space narrows |
|---|---|---|---|
| Login and verification | Focused form with reachable actions above the keyboard | Keep a readable form width and use spare space for branding or instructions | The current step, field and errors |
| Shop setup | One step at a time | Step navigation beside the active form | The edited field, GST lookup result and draft |
| Trial activation | Terms and action in one flow | Benefits beside terms and activation status | The current terms, consent and pending operation |
| Billing | Search or cart with a persistent total | Search and editable cart side by side | The active search, cart line or checkout step |
| Inventory and customers | List followed by detail or editor | List beside selected record and related activity | The active record or draft, with the filtered list one Back action away |
| Reports | One chart or detail view at a time | Related charts and details together | The active chart, date range and filters |

These examples define behaviour when each feature ships. In medium or short windows, show a summary or collapse secondary content before crowding the main task. Choose a layout using live width, height, keyboard, text size and usable regions. An unfolded device in split view may still need one pane.

### State ownership and fold handling

- Keep one state owner per active workflow above the layout switch. Compact and expanded views render the same state. Keep stable navigation and record identities so a resize never starts a second workflow. Track which pane the merchant last used, including keyboard and accessibility interactions.
- Preserve edits, validation, selection, scroll anchors and open dialogs. Restore focus and cursor position where the OS permits. Keep passwords and verification codes out of persisted UI state. Recover durable business drafts and operation identifiers after process recreation only within the authorized account and shop.
- Keep shop creation, trial acceptance, checkout and sync independent of view lifetime. Reattach to the operation after resizing. If the process was terminated, recover its outcome using sections 4 and 5. Recreating a view must never resubmit a command or consume another invoice number.
- On Android use [window size classes](https://developer.android.com/develop/ui/compose/layouts/adaptive/use-window-size-classes) and [folding features](https://developer.android.com/develop/adaptive-apps/guides/foldables/learn-about-foldables) for posture and hinge bounds. On iPhone Duo use [adaptive navigation and reserved regions](https://developer.apple.com/design/human-interface-guidelines/designing-for-iphone-duo). Respect native bars, safe areas and gestures.
- Support flat, folded, book and tabletop postures wherever exposed. Keep controls and dialogs clear of the hinge. For example, show the invoice above the fold and actions below in tabletop mode, or catalogue and cart on opposite sides in book mode. When posture data is unavailable, adapt to available space.
- Continue immediately when the OS transfers the app to the other display. Some [cover-screen settings](https://www.samsung.com/us/support/answer/ANS10003219/) suspend the app on close. Respect device lock and resume the same task after unlock and any required authentication.

### Transition tests for every feature

Start with a live task, change the layout and continue interacting. Run each sequence in both directions. Assert the visible pane, navigation history, entered values, selection, scroll position and business outcome. A static screenshot cannot prove continuity.

| Transition | Required proof |
|---|---|
| Outer → inner → outer and inner → outer → inner | Start editing on one display and continue on the other. Switch tasks while open, then close and confirm the newly active task remains visible. |
| Portrait → landscape → portrait and full screen → split view → full screen | Resize during entry with the keyboard open. Verify reachable actions, long translations, large text, screen reader focus and reduced motion. |
| Flat → book or tabletop → flat | Verify content, menus, dialogs and primary actions remain usable around the fold on supported devices. |
| Fold during submission, suspension or recreation | Verify one shop, one trial operation or one issued invoice as applicable. Check recovery after interruption, including an offline cart and pending uploads. |

Automate these tests for every feature from its first checkpoint. Where a simulator cannot reproduce a posture, exercise equivalent layout and state changes in automated tests and verify the actual transition on hardware. Before every production release, run the suite on physical Android foldables and iPhone Duo, including both cover-screen behaviours where configurable. Record device, OS, settings and results. Missing hardware coverage remains an open release check.

### Visual system shared with the web

Use the [web design tokens](../frontend/shared/ui/styles/tokens.css) for brand colours, radius and typography. Keep native interaction and accessibility rules in each platform’s theme adapter. A CSS unit does not determine a physical touch target.

- **Generate native themes.** Resolve the CSS cascade, inherited variables, `color-mix()` and transparency for every palette in light and dark modes. Preserve alpha and verify contrast over the actual surfaces. Generate Kotlin and Swift theme types, compare representative values with browser-computed colours and fail CI on stale output. Skip legacy `--app-*` aliases and web-only layout values.
- **Every web palette, both brightness modes.** Offer the same palette choice and the same system, light and dark preference as the [web theme service](../frontend/shared/ui/src/theme/ib-theme.service.ts). The web keeps both preferences on the device, so mobile does too. Use a neutral static launch screen and apply the saved theme on the first app-rendered screen. Avoid blocking the UI thread to load it.
- **Brand colours over platform colours.** Map the tokens onto the Material colour roles once and turn dynamic colour off on Android. Set accent and semantic colours through one theme environment on iOS. Feature code reads roles such as surface, ink, primary and the status tones, never literal values.
- **Typefaces.** Use Plus Jakarta Sans for display text and IBM Plex Sans for body text, as the web does. The web ships WOFF2 conversions. Bundle the upstream TTF or OTF files named in the [font licence file](../frontend/shared/ui/fonts/LICENSE) and ship the same attribution. Use system fallback fonts for missing Indic glyphs, and check line height and clipping in each script. Scale all text with the system text size. Use tabular figures for amounts.
- **Documents stay light.** Invoices, receipts and shared PDFs always render dark ink on a light page whatever the app theme, as web print does.
- **Brand assets.** Derive the app icon, the Android adaptive and monochrome icons and the launch screen from the [Sankrav Retail v3 receipt icons](../frontend/sankrav-retail/public/icons/). Keep the launch screen static with no artificial delay.

### Native component and layout checks

- Start with the login components in Checkpoint 0. Introduce pickers, list rows, sheets, dialogs and reusable states as features need them. Keep the components native on each platform and use the same semantic roles.
- Use one spacing and type scale per platform. Enforce hit areas of at least [48 × 48 dp on Android](https://developer.android.com/develop/ui/compose/accessibility/api-defaults) and [44 × 44 pt on iOS and iPadOS](https://developer.apple.com/design/human-interface-guidelines/buttons). The web token is `2.75rem`, which can resolve to 44 CSS pixels. Test the interactive area and adjacent target overlap independently of the visible icon size.
- Design applicable loading, empty, error, offline and access-denied states with a recovery action. Reserve skeletons for noticeable content waits. Keep unrelated actions usable.
- Use platform transitions, keep motion short and honour reduced motion. Draw edge to edge with correct insets on Android. Respect safe areas and keyboard avoidance on iOS.
- Render a component gallery through Compose and SwiftUI previews and reuse it for snapshot tests. Evaluate Roborazzi or Paparazzi on Android and swift-snapshot-testing on iOS in Checkpoint 0.
- At each milestone compare the web and both apps for colour, type, status tones and terminology. Snapshot the component gallery and milestone screens in every palette, light and dark modes, compact and expanded widths, and at the largest text size with the longest translation for each screen. Check all nine locales for clipping.

### Localization from the first screen

Use the [merchant web translations](../frontend/sankrav-retail/public/assets/i18n/) as the terminology reference. Maintain native Android string resources and Apple String Catalogs. Each milestone covers these languages.

| Language | Locale | Language | Locale | Language | Locale |
|---|---|---|---|---|---|
| Bengali | `bn-IN` | English | `en-IN` | Gujarati | `gu-IN` |
| Hindi | `hi-IN` | Kannada | `kn-IN` | Malayalam | `ml-IN` |
| Marathi | `mr-IN` | Tamil | `ta-IN` | Telugu | `te-IN` |

Fail CI for missing translations, mismatched placeholders and hardcoded user-facing strings. Include validation errors, accessibility labels, trial states, offline warnings and receipt text. Use locale-aware presentation for dates, currency and quantities while keeping contract values unchanged. Exercise long translations and large text on narrow and wide layouts. Verify language switching preserves the current shop and unfinished form.

### Performance budgets and evidence

Choose reference devices at Checkpoint 0. Include a low-memory Android phone, an older supported iPhone, tablets on both platforms, an Android foldable and iPhone Duo. Cover the oldest supported OS for each platform. Use physical devices and optimized builds for performance. Simulators and emulators provide functional coverage.

Start measuring launch and input at Checkpoint 1. Add each journey as soon as it exists. The targets below are provisional until repeatable baselines exist. Keep automated build and static checks mandatory from day one. Confirm the device, workload, threshold and repeatability of each benchmark before enforcing it. Investigate misses and document any proposed adjustment with evidence before changing an agreed target.

For catalogue work, seed deterministic 10,000, 50,000 and 100,000 product datasets where supported. Record actual accepted counts, batch and customer mix, pending queue depth and cart size. Include both idle and concurrent import runs. If a supported limit prevents a proposed dataset, measure the largest supported case and document that limit. Fixed inputs make regressions distinguishable from workload changes.

| Journey | Starting budget on the low-end reference device |
|---|---|
| Cold launch to a usable login or home screen | P90 ≤ 2 seconds, with the primary control ready for input |
| Taps, typing and cart edits | P95 ≤ 100 ms to visible feedback, independent of sync or network |
| Scrolling the catalogue and invoice lists | No frozen frames, and at most 1% slow frames at the display refresh rate |
| Local catalogue search and barcode lookup | P95 ≤ 150 ms from keystroke or scan to displayed results |
| Offline checkout | P95 ≤ 500 ms from confirm to the issued invoice on screen, including both authority checks and every durable write. Time PDF readiness separately. |
| Snapshot download and promotion | Input and checkout stay within their respective budgets during import and promotion |
| Memory | After warm-up, measure retained memory at the same idle point after each group of ten sales through 100 sales. Require no sustained growth beyond baseline variation. Record the peak separately. |
| Download size | Record the optimized per-device download estimate at Checkpoints 0 and 1. Set a per-platform byte limit from the first representative build and track deltas on subsequent builds. |

Record the build, device, OS, display refresh rate, dataset, network conditions, warm-up, sample count and P50, P90 and P95 for timed journeys. Repeat a failed run under the same conditions and retain both results. Investigate inconsistent runs. A reproducible miss of an agreed budget blocks the checkpoint. Measure network waits separately to distinguish slow services from UI delays.

### Engineering rules for responsive screens

- **Launch.** Render a safe initial screen while loading local state. Defer network calls, database upgrades and permit checks until after the first frame. Keep protected content hidden and issuance disabled until session, storage and authority checks finish.
- **Main thread.** Move database access, cryptography, large JSON decoding and snapshot import off the UI thread. Fail debug and test builds on detected violations using [Android StrictMode](https://developer.android.com/reference/android/os/StrictMode) and [Xcode runtime checks](https://developer.apple.com/documentation/xcode/diagnosing-performance-issues-early). These tools detect only some blocking work, so profile launch and checkout on real devices.
- **Rendering.** Keep state immutable, give list items stable identities and keep observation narrow so a quantity change redraws one row. On Android review the Compose compiler stability reports for hot composables and give lazy lists keys and content types. On iOS use fine-grained observable models and lazy containers, and keep work out of `body`.
- **Android release builds.** Enable R8 shrinking and optimization. Generate Baseline and startup profiles from the same Macrobenchmark journeys used for measurement.
- **Storage.** Follow the transaction boundaries in section 5. Index exact barcode matches and benchmark prefix and full-text name search on the reference datasets. Page long lists.
- **Network.** Share one connection pool with HTTP/2, compression and explicit timeouts. Avoid a request waterfall at launch. Cancel obsolete screen reads. Keep committed uploads and in-flight financial operations independent of view lifetime.
- **Checkout integrity.** Keep both authority checks and every required durable write on the checkout path. Optimize around them.
- **Perceived speed.** Local actions update at once. Sync runs in the background with visible state. Show skeletons only for waits a user would notice.
- **Field evidence.** Use Android vitals and MetricKit where available to track startup, hangs, frame delays and crashes. Record aggregate sync failures by safe error category and app version. Exclude personal data, shop identifiers, tokens, invoice payloads and raw errors. These reports complement repeatable device tests.

Use [Android Macrobenchmark](https://developer.android.com/topic/performance/benchmarking/macrobenchmark-overview) and [XCTest performance tests](https://developer.apple.com/documentation/xctest/performance-tests) for the device runs. Include PDF readiness and sync recovery in the recorded timings and profile regressions.

## 7. Upgrades, account deletion and release checks

### Upgrade and recovery evidence

Test every supported upgrade path with a draft, pending trial acceptance, an active number range and unsynchronized invoices. Interrupt the migration, restart it and simulate storage exhaustion. Verify the original invoice bytes, operation identities, cursor and upload state before resuming. Never resolve an upgrade failure by deleting the local store. An issued offline invoice may exist only on that device.

Test fresh installation, reinstall, restored backups, device transfer and missing keys separately. Confirm an old credential alone cannot restore authority and a new installation cannot clone a usable invoice range. Verify recovery or export for inaccessible pending sales under the existing authorization rules.

### Account deletion and privacy

Plan the deletion journey alongside registration, because a merchant who never creates a shop still needs an account recovery and deletion path. Provide in-app initiation on both platforms and a discoverable web request route for Google Play. Verify the published URL and test the end-to-end request with and without shop ownership. See [Apple account deletion guidance](https://developer.apple.com/support/offering-account-deletion-in-your-app/) and [Google Play account deletion requirements](https://support.google.com/googleplay/android-developer/answer/13327111?hl=en).

Verify what the [billing account closure API](../../src/backend/sankrav-retail/Sankrav.Retail.Api/Controllers/BillingController.AccountClosures.cs) actually closes. Test user identity deletion separately from shop or billing closure, including staff with no billing authority. Document how pending invoices are recovered, what data is deleted or retained and why, and how users receive confirmation. Check the privacy disclosures against the telemetry actually collected.

### Completion checklist

- [ ] A clean checkout builds both apps and demonstrates that deliberately introduced violations fail the required checks.
- [ ] Both platforms complete onboarding through confirmed trial activation against the merchant API. Recovery tests cover interrupted shop creation and trial acceptance.
- [ ] Release artifacts retain the approved Android and Apple minimums. Both platforms pass tests on the oldest supported and latest stable OS.
- [ ] All nine languages pass translation checks. Every feature passes automated transition tests with the active task preserved in both directions.
- [ ] Physical Android foldable and iPhone Duo results cover both displays, supported partial folds, interrupted operations and resume after suspension before each production release.
- [ ] Both platforms issue and display an invoice offline, recover it after restart and synchronize it exactly once under the web rules.
- [ ] Generated theme tokens match the web source. Snapshots cover every palette, both brightness modes, compact and expanded widths, the largest text size and the longest locale.
- [ ] Each available journey has repeatable results for both platforms. Record calibrated thresholds, download sizes, memory trends and P50/P90/P95 timings. Resolve confirmed budget failures before release.
- [ ] Authentication tests cover lost refresh responses, secure reauthentication, browser handoff, shared-address throttling and isolation of pending invoices.
- [ ] The supported offline roles are documented and tested. Changing the user or session prevents reuse of an earlier permit. Independent staff issuance requires verified server support.
- [ ] Checkout during catalogue import meets the latency and durability requirements. Failed PDF sharing preserves the original invoice.
- [ ] Supported client and database versions pass compatibility and interrupted upgrade tests. Backup, transfer, reinstall and missing-key cases preserve isolation.
- [ ] Release evidence covers accessibility, secure storage, real-device performance, privacy-safe diagnostics and sync recovery on both platforms.
- [ ] Verify in-app deletion, the external deletion request page, privacy declarations, post-trial payment rules and any testing-track requirements for each publishing account.

Physical printer support will be planned separately. It does not block offline invoice issuance or the first public release.
