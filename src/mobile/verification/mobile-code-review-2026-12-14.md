# Sankrav Retail mobile code review

**14 December 2026** · [main at c47a33b5c](https://github.com/chanakya-net/Sankrav.Retail/commit/c47a33b5cdb9b6277bc0af90564ee87aa969d742) · Android, iOS and iPadOS

> [!NOTE]
> This report describes the code **before the fixes**. Each source link opens the reviewed revision so the line numbers remain useful.
> [PR #1076](https://github.com/chanakya-net/Sankrav.Retail/pull/1076) maps the findings to the mobile changes and lists what still needs release testing.
> The [follow-up mobile checks](https://github.com/chanakya-net/Sankrav.Retail/actions/runs/49352900698) passed on Android, iOS and iPadOS.
> The apps now require a directory check after an uncertain customer or supplier save. Preventing duplicates across devices still requires API support.

**Original recommendation — hold distribution.** Both native onboarding journeys recovered from lost replies in live local tests. Risks include duplicate customer and supplier records, owners stuck in recovery, stale shop information after access changes and incorrect dashboard figures. The [mobile CI run](https://github.com/chanakya-net/Sankrav.Retail/actions/runs/49324330837) also failed on both Android images.

This review records **46 findings** across the native apps and their checks, including **12 high**, **32 medium** and **2 low**. Both platforms share 31 findings. Eight are specific to iOS and seven to Android. For 21 findings, focused tests, live API calls, CI logs or build outputs support at least part of the failure path. The other 25 are based on source review. The counts include test gaps and conditional risks.

| Area | High | Medium | Low | Total |
|---|---:|---:|---:|---:|
| [Sign-in, session and first shop](#A1) | 3 | 9 | 0 | 12 |
| [Trial, affiliation and subscription](#B1) | 3 | 5 | 0 | 8 |
| [Customers, suppliers and GST lookup](#P1) | 2 | 5 | 1 | 8 |
| [Dashboard and reporting](#D1) | 3 | 2 | 1 | 6 |
| [Adaptive layouts, navigation and accessibility](#U1) | 0 | 6 | 0 | 6 |
| [Tests, diagnostics and distribution](#Q1) | 1 | 5 | 0 | 6 |

## Original priorities

| Order | Findings | First change | Acceptance criterion |
|---|---|---|---|
| 1 | [Q1](#Q1) | Give the shared Android chips a minimum layout height and test the actual hit area separately. | Both device jobs pass with all negative controls intact. |
| 2 | [A2](#A2), [A3](#A3) | Clear obsolete workspace data and make sign-out failures explicit. | Removing a membership clears prior data. A failed sign-out cannot silently restore a shared-device session. |
| 3 | [A1](#A1), [B1](#B1), [B8](#B8) | Distinguish rejected operations, unknown outcomes and later changes in coverage. | Owners can recover from lock contention, changed billing access and a paid upgrade without repeating a committed action. |
| 4 | [P1](#P1), [P2](#P2) | Add server-supported retry protection for party creation and carry the GST number through manual entry. | A lost response leaves one record per requested role. The saved registration matches what the merchant confirmed. |
| 5 | [D1](#D1), [D2](#D2), [D3](#D3), [B2](#B2) | Preserve signs, metric identity and unavailable states. Separate the subscription term from trading authority. | Financial cards agree with API values and no unverified trading assurance appears. |

The [editor resize regression](#U1) also affects the party changes. Coordinate API and mobile releases for changes to retry behavior.

## Scope and evidence at the reviewed revision

The review covered the complete tracked [mobile tree](https://github.com/chanakya-net/Sankrav.Retail/tree/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/) at the pinned revision, including 74 Kotlin and 69 Swift files. Native checks analyzed 72 handwritten Kotlin and 67 handwritten Swift files. The four generated token and state files were checked through regeneration. The scope also included native build settings, manifests, resources, localization, profiles, test harnesses, [mobile CI](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/.github/workflows/mobile.yml), [quality tooling](https://github.com/chanakya-net/Sankrav.Retail/tree/c47a33b5cdb9b6277bc0af90564ee87aa969d742/scripts/quality/mobile/) and relevant merchant API handlers, validation and persistence. The merchant web and licensing services were examined where they affect the mobile flows.

**High** means a release gate fails or a credible path exists to duplicate records, misleading financial or access information, exposure of stale shop data or blocked onboarding. **Medium** means a user-visible failure, resilience gap or material test blind spot. **Low** means a narrower risk with a smaller expected impact. Each finding names its evidence, explains the failure and gives a fix and regression case. Source review means the scenario was traced in code without a dedicated reproduction. “Both” covers the two native implementations.

| Verification | Observed result |
|---|---|
| Shared checks | `bun run check:mobile` passed 16 repository/diagnostic tests and 2 asset tests. Generated assets matched. Both catalogs contained the same 376 keys across nine locales. |
| Android build | `bun run check:android` passed, including 45 JVM unit tests, static checks, release packaging and profile checks. |
| Android devices | On clean Pixel 6 emulators with API 33 and 37.2, 17/18 tests passed per image. Both failures match GitHub Actions. See [Q1](#Q1) for the isolated fix experiment. |
| iOS | `bun run check:ios` passed 68 tests on an iPhone 17 simulator running iOS 27.2. The verifier reported no runtime warnings. Unsigned Staging and Release builds passed. The separate iOS 18 CI job passed. |
| Isolated merchant and licensing stack | Built an isolated stack with synthetic identities, a seeded development trial policy and local mail capture. Android JVM and iOS simulator onboarding passed for non-GST shops and for manual GST entry with both committed replies dropped. Each interrupted run recorded exactly one shop POST and one trial POST. |
| Browser handoff and deletion | Registration and password reset passed. The standalone deletion journey failed once at sign-in, then passed with diagnostics and on an unchanged rerun. The cause of the first failure remains unknown. |
| Additional live API checks | Repeated identical customer and supplier creates produced distinct persisted IDs. The merchant API accepted a seven-digit customer phone number with zero-day terms, rejected malformed phones, and returned `409 Licence.Busy` with zero memberships when the test actor row was locked. |
| Focused probes | Disposable Kotlin, Swift, Compose and hosted SwiftUI tests exercised cancellation, storage failures, changed memberships, competing coverage, malformed responses, form selection and formatting. Probe outcomes are identified in the findings. They are separate from the stock suite counts. |

The isolated databases, test containers and temporary devices were removed. All accounts used in the tests were synthetic. No production services or live SMS were used. [Verification limits and release checks](#limits) appear at the end.

## Session, authentication and first shop

<a id="A1"></a>

### A1 · High · Both · A rejected first-shop request can trap the owner in recovery

*Live API and client probes*

Holding the test owner’s database row lock during first-shop creation made the isolated merchant API return HTTP 409 `Licence.Busy` and a subsequent membership read returned HTTP 200 with zero shops. The failure happens before the shop is created. By this point both clients have saved the uncertain marker. They recognize two other conflicts but classify this one as uncertain. With zero memberships, Refresh just rereads an empty list. The Kotlin probe returned Reconcile twice and the Swift probe returned Uncertain twice, including reopen. The same impasse is possible if the process dies after writing the marker but before dispatch.

**Fix and verify** — Distinguish a proven pre-commit refusal from an ambiguous result. For this specific busy refusal, check membership and restore the reviewed draft for an explicit retry in the original shopless scope. For genuine uncertainty, add a server-owned first-shop operation ID and outcome lookup or a supported resolution path. Never blindly retry under a refreshed, possibly shop-scoped token. Test busy, process death before send, dropped response after commit and membership appearing during recovery.

Sources — [CreateShopCommandHandler.cs L37](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/backend/sankrav-retail/Sankrav.Retail.Application/Features/Shops/Commands/CreateShop/CreateShopCommandHandler.cs#L37-L49) ·
[CreateShopCommandHandler.cs L133](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/backend/sankrav-retail/Sankrav.Retail.Application/Features/Shops/Commands/CreateShop/CreateShopCommandHandler.cs#L133-L140) ·
[ShopSetupAccess.cs L128](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/backend/sankrav-retail/Sankrav.Retail.Application/Features/Shops/Setup/ShopSetupAccess.cs#L128-L129) ·
[FirstShop.kt L56](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/shops/FirstShop.kt#L56-L77) ·
[FirstShop.kt L116](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/shops/FirstShop.kt#L116-L161) ·
[ShopContracts.swift L110](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/API/ShopContracts.swift#L110-L161) ·
[ShopScreen.kt L347](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/shops/ShopScreen.kt#L347-L354) ·
[RetailRootView.swift L167](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/App/RetailRootView.swift#L167-L171)

<a id="A2"></a>

### A2 · High · iOS · A live role or shop change leaves the workspace on an obsolete account

*Swift model probe*

The API can select another shop or no shop during rotation after membership changes. Swift installs the successor after checking user, session and secret. The previous account then fails the shop/role check with `superseded`. The dashboard and workspace handlers quietly return, keeping the old model and any previously displayed business data. A Swift probe removed the only shop from the refresh response and got `superseded` twice. The model still returned the original dashboard shop with no error or notice while the session held zero memberships. No unauthorized server read was demonstrated.

**Fix and verify** — Distinguish an obsolete request from an authoritative scope change in the current session. Invalidate the old workspace, cancel in-flight reads and drafts, and route through current membership selection or reauthentication. Test removal, owner-to-staff demotion and an old response arriving after a manual switch. Verify the old data disappears without signing out a newer unrelated session.

Sources — [AuthSessionService.cs L103](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/backend/sankrav-retail/Sankrav.Retail.Application/Features/Auth/Services/AuthSessionService.cs#L103-L120) ·
[AuthShopSelection.cs L30](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/backend/sankrav-retail/Sankrav.Retail.Application/Features/Auth/DTOs/AuthShopSelection.cs#L30-L55) ·
[MerchantSession.swift L128](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/Session/MerchantSession.swift#L128-L138) ·
[MerchantSession.swift L149](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/Session/MerchantSession.swift#L149-L157) ·
[MerchantSession.swift L195](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/Session/MerchantSession.swift#L195-L216) ·
[RetailModel.swift L353](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/App/RetailModel.swift#L353-L366) ·
[RetailModel+Workspace.swift L384](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/App/RetailModel+Workspace.swift#L384-L413)

<a id="A3"></a>

### A3 · High · Both · Failed local cleanup plus a failed revoke can restore a signed-out account

*Both session probes*

A merchant taps Logout. The UI returns to sign-in before credential deletion is confirmed. If storage cannot be updated and the revoke does not reach the server, the old durable credential can survive. Android's detached flag lasts only for this object. iOS tries a second pending write, which can fail on the same unavailable vault. Fault-injection probes on both clients rejected local cleanup, dropped the revoke, then restored the previous user from the same store with a valid fixture response. Both apps report storage failure. On a shared device, the next person could see the previous merchant’s account.

**Fix and verify** — Immediately hide protected data, separately track completion of local invalidation and remote revocation, and provide a blocking recovery message and retry if local removal cannot be confirmed. Invalidate an independent installation/session binding where possible. Avoid a promise of persistent logout if all durable writes failed. Test offline plus disk/Keychain failure, recovery after restart, and successful local removal with an unavailable server.

Sources — [RetailModel.kt L129](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/RetailModel.kt#L129-L135) ·
[Sessions.kt L37](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/core/session/Sessions.kt#L37-L42) ·
[Sessions.kt L50](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/core/session/Sessions.kt#L50-L79) ·
[RetailModel.swift L127](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/App/RetailModel.swift#L127-L132) ·
[MerchantSession.swift L35](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/Session/MerchantSession.swift#L35-L43) ·
[MerchantSession.swift L54](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/Session/MerchantSession.swift#L54-L68)

<a id="A4"></a>

### A4 · Medium · Android · Cancelling a screen read can cancel an in-flight credential rotation

*Kotlin cancellation probe*

A dashboard period change cancels the prior job. If it owns refresh, cancellation reaches the network call after the pending marker is written and the in-memory session cleared. In the Kotlin probe, cancelling the reader after the server saw refresh left `hasSession() == false` and the next read threw `SessionExpired`. Keep the protection against replay and move ownership of the exchange to the session.

**Fix and verify** — Give the session a single shared rotation task with its own bounded lifetime. Let callers cancel their wait. Gate publication on the session generation, keep logout authoritative and retain the pending marker on ambiguous failure. Cancel one of several readers during refresh and verify one exchange, one durable successor and no obsolete screen update.

Sources — [RetailModel.kt L380](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/RetailModel.kt#L380-L389) ·
[WorkspaceController.kt L65](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/WorkspaceController.kt#L65-L73) ·
[Sessions.kt L161](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/core/session/Sessions.kt#L161-L164) ·
[Sessions.kt L173](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/core/session/Sessions.kt#L173-L207) ·
[AuthSessionService.cs L86](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/backend/sankrav-retail/Sankrav.Retail.Application/Features/Auth/Services/AuthSessionService.cs#L86-L90)

<a id="A5"></a>

### A5 · Medium · Android · Resending a code can leave the previous code in the editor

*Compose probe*

Resend constructs a new challenge with an empty code, but the form is keyed only by step. The input remembers its initial text and sends edits one way. A focused Compose probe entered a six-digit synthetic value and cleared the backing state without remounting the field. The masked field still held six characters. The visible state can disagree with the submitted code and typing can append to the old value.

**Fix and verify** — Reset the secure input on challenge identity change or synchronize model-driven replacements without overwriting active typing. Never put the code in saved instance state. Test resend on the same step, entering a new code with leading zeros and resizing while editing.

Sources — [AuthenticationFlow.kt L58](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/auth/AuthenticationFlow.kt#L58-L91) ·
[AuthState.kt L40](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/auth/AuthState.kt#L40-L47) ·
[AuthScreen.kt L143](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/auth/AuthScreen.kt#L143-L161) ·
[RetailScreen.kt L273](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/RetailScreen.kt#L273-L284) ·
[Input.kt L53](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/core/ui/Input.kt#L53-L79)

<a id="A6"></a>

### A6 · Medium · Android · SMS normalization changes the meaning of a national number

*Source review*

The client prepends +91 to every ten-digit national input. The merchant deliberately accepts bare Indian numbers only when they start with 6–9. Adding a country prefix moves a leading-zero or invalid national input onto the international validation path. Android also rejects some separators the server accepts. This can send an unintended verification request. No live SMS was sent.

**Fix and verify** — Pass the original trimmed number to the authority as iOS does, or share exact normalization fixtures before transforming it. Cover valid national numbers, leading zero, unsupported default countries, punctuation and full international input. Assert what the server receives.

Sources — [AuthenticationFlow.kt L57](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/auth/AuthenticationFlow.kt#L57-L69) ·
[PhoneNumberFormat.cs L25](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/backend/sankrav-retail/Sankrav.Retail.Domain/ValueObjects/PhoneNumberFormat.cs#L25-L56) ·
[PhoneNumberFormat.cs L78](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/backend/sankrav-retail/Sankrav.Retail.Domain/ValueObjects/PhoneNumberFormat.cs#L78-L104) ·
[Identity.swift L23](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/API/Identity.swift#L23-L26)

<a id="A7"></a>

### A7 · Medium · iOS · Editing a verification address can restore the original login address

*Swift form probe*

Start with address A on login, use registration or reset with address B, open the inbox step and tap Edit. Moving to the mail step copies the login identifier into the corrected address again. A Swift probe returned A. Editing the phone after a code request similarly reseeds from a non-email identifier, including an empty one.

**Fix and verify** — Seed only on initial entry from login. Preserve the current destination for Edit, show a masked destination on the inbox screen and clear only secrets when changing steps. Test A → B → Edit → resend for email and phone.

Sources — [IdentityForm.swift L33](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Features/Authentication/IdentityForm.swift#L33-L39) ·
[IdentityView.swift L57](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Features/Authentication/IdentityView.swift#L57-L66) ·
[IdentityView.swift L97](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Features/Authentication/IdentityView.swift#L97-L110)

<a id="A8"></a>

### A8 · Medium · Both · Phone authentication can disappear or stop responding after a transient failure

*Source review*

Android probes availability only at startup and converts connectivity failures to false. A later reconnect leaves SMS hidden. iOS refreshes availability on returning to the identity screen, but failure also becomes false. If a challenge is already visible, Verify and Resend can return immediately with no explanation.

**Fix and verify** — Separate disabled from temporarily unknown, retry on foreground/connectivity recovery and offer an explicit retry. When the deployment disables SMS mid-flow, show the reason and provide a usable alternate route. Test offline launch, reconnect, and returning from a messages app while offline.

Sources — [RetailModel.kt L78](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/RetailModel.kt#L78-L100) ·
[AuthScreen.kt L69](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/auth/AuthScreen.kt#L69-L76) ·
[Identity.swift L3](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/API/Identity.swift#L3-L10) ·
[RetailModel.swift L61](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/App/RetailModel.swift#L61-L68) ·
[RetailModel.swift L106](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/App/RetailModel.swift#L106-L125) ·
[RetailModel.swift L419](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/App/RetailModel.swift#L419-L424)

<a id="A9"></a>

### A9 · Medium · iOS · The deletion request outcome is missing from the screen that starts it

*Source review*

The More menu offers account deletion. After confirmation, the model sets a success flag or a notice. The More list, subscription and party screens do not display either result. The dashboard ledger, placeholder and onboarding pane do. A user can remain on More, see no acknowledgment and find the action disabled.

**Fix and verify** — Present the pending, accepted and failed results at the root or in a dedicated account sheet independent of the underlying tab. Announce them for VoiceOver. Test cancel, HTTP 202, throttling and offline submission from More and the expanded sidebar. Verify one request after confirmation.

Sources — [DashboardChromeView.swift L228](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/App/DashboardChromeView.swift#L228-L280) ·
[DashboardChromeView.swift L313](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/App/DashboardChromeView.swift#L313-L326) ·
[RetailRootView.swift L15](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/App/RetailRootView.swift#L15-L48) ·
[RetailModel.swift L135](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/App/RetailModel.swift#L135-L140) ·
[DashboardLedgerBodyView.swift L158](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Features/Dashboard/DashboardLedgerBodyView.swift#L158-L165) ·
[DashboardView.swift L271](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/App/DashboardView.swift#L271-L280)

<a id="A10"></a>

### A10 · Medium · iOS · Logout during rotation sends no revoke request

*Swift session probe*

Rotation clears the active session before awaiting the network. Sign-out looks for a credential only in that active value. In a delayed refresh probe, sign-out discarded the late response locally and sent zero revocations. If the server already rotated, the remote device session can stay listed and active. The current test only checks the local vault.

**Fix and verify** — Preserve a revocation path for a session being rotated. Serialize remote logout with the exchange, or revoke by stable session identity through an authorized API. Never use the predecessor for another refresh. Test a delayed successful rotation and an ambiguous failure, then check the server's device-session state as well as the vault.

Sources — [MerchantSession.swift L54](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/Session/MerchantSession.swift#L54-L68) ·
[MerchantSession.swift L160](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/Session/MerchantSession.swift#L160-L191) ·
[SessionTests.swift L67](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetailTests/SessionTests.swift#L67-L81) ·
[AuthSessionService.cs L138](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/backend/sankrav-retail/Sankrav.Retail.Application/Features/Auth/Services/AuthSessionService.cs#L138-L162)

<a id="A11"></a>

### A11 · Medium · iOS · The first-shop form can save contradictory states and discard lookup edits

*Source review*

The form exposes the address state and the tax state separately. For an unregistered shop the user can enter one state and pick an unrelated code. For a registered shop, changing a previously verified GSTIN can replace the whole draft. Restoring an expired lookup also loses the old lookup identity, so fetching the same number can overwrite corrected business details. Android's state picker writes the code and name together, and its lookup generally fills blank fields.

**Fix and verify** — Derive the state label and code from one selection where they should agree. If different addresses are supported, explicitly label the two meanings. Track edited fields separately from provider suggestions. Ask before discarding unrelated edits. Test a changed GSTIN, refreshed expired lookup, manually corrected address and a non-GST state mismatch.

Sources — [ShopSetupView.swift L63](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Features/Shops/ShopSetupView.swift#L63-L80) ·
[ShopSetupView.swift L121](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Features/Shops/ShopSetupView.swift#L121-L136) ·
[ShopDraft.swift L46](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Features/Shops/ShopDraft.swift#L46-L62) ·
[ShopDraft.swift L72](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Features/Shops/ShopDraft.swift#L72-L101) ·
[ShopDraft.swift L116](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Features/Shops/ShopDraft.swift#L116-L142) ·
[ShopScreen.kt L203](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/shops/ShopScreen.kt#L203-L208) ·
[GstLookup.kt L45](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/shops/GstLookup.kt#L45-L62)

<a id="A12"></a>

### A12 · Medium · Both · GST status is missing from some review paths

*Source review*

The merchant sends a registration status separately from taxpayer type. iOS shop lookup drops status and infers a regime from taxpayer type alone. Both party flows can show a successful fetch and prefill a registration type without showing a non-active or missing status. Android shop setup already displays the returned status. Fetching a record does not establish that it is active.

**Fix and verify** — Preserve and show the returned status with localized unknown and inactive states. Avoid auto-selecting a regime on ambiguous evidence. Keep the merchant's explicit confirmation and server validation. Exercise active, cancelled, suspended and missing status with synthetic lookup data. Confirm the provider's actual vocabulary before finalizing copy.

Sources — [ShopGstLookupContracts.cs L9](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/backend/sankrav-retail/Sankrav.Retail.Application/Features/Shops/GstLookup/ShopGstLookupContracts.cs#L9-L19) ·
[ShopContracts.swift L3](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/API/ShopContracts.swift#L3-L19) ·
[ShopDraft.swift L84](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Features/Shops/ShopDraft.swift#L84-L101) ·
[GstLookup.kt L39](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/shops/GstLookup.kt#L39-L62) ·
[PartyModels.kt L239](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/parties/PartyModels.kt#L239-L260) ·
[PartyContracts.swift L358](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/API/PartyContracts.swift#L358-L378) ·
[CustomersView.swift L226](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Features/Parties/CustomersView.swift#L226-L236) ·
[SuppliersScreen.kt L309](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/parties/SuppliersScreen.kt#L309-L316)

## Trial, affiliation and subscription

<a id="B1"></a>

### B1 · High · Both · An applied trial receipt can lock out a paid shop

*Both recovery probes*

Interrupt the app between trial application and entitlement confirmation. Before the next open, activate a paid term. Both paths consult the saved attempt first and require the current term to be a trial. Android returns Review before reaching cleanup. iOS returns Pending and keeps the record. Two consecutive opens in the probes returned those same results even though both normal access evaluators accepted the exact paid status. There is no need to accept another trial.

**Fix and verify** — Separate the historical operation outcome from the shop's current access. Once the operation is confirmed applied, reconcile a different valid, synchronized term through normal access, archive the settled attempt and avoid labelling paid access as trial success. Keep uncertain or incomplete evidence pending. Test restart before acknowledgment, subsequent paid/complimentary coverage, expired access and pending synchronization.

Sources — [Trials.kt L25](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/trial/Trials.kt#L25-L38) ·
[Trials.kt L102](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/trial/Trials.kt#L102-L113) ·
[TrialModels.kt L128](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/trial/TrialModels.kt#L128-L146) ·
[TrialActivation.swift L14](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/Session/TrialActivation.swift#L14-L30) ·
[TrialActivation.swift L124](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/Session/TrialActivation.swift#L124-L148) ·
[TrialContracts.swift L97](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/API/TrialContracts.swift#L97-L113)

<a id="B2"></a>

### B2 · High · Both · The subscription timeline can promise trading while authority is unavailable

*Swift probe and source review*

The “Everything works” line is selected from an Active term even if the separate trading-authority call failed, entitlement delivery needs review or the last successful response has expired. A failed status refresh retains the previous authority. A Swift probe for Active plus NeedsReview synchronization yielded the success timeline and no attention indicator. The API makes a distinct local trading decision. This is misleading presentation. Server-side enforcement still applies.

**Fix and verify** — Display term, synchronization and local trading status independently. Only describe trading as verified while the latest response for this shop is valid and coherent. A failed refresh should mark the prior result stale with a timestamp. Recheck on foreground, expiry and relevant changes. Exercise Active plus 403, 503, NeedsReview, elapsed validity, closure and observe-only mode.

Sources — [ShopTradingAuthorityReader.cs L38](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/backend/sankrav-retail/Sankrav.Retail.Infrastructure/Licensing/ShopTradingAuthorityReader.cs#L38-L51) ·
[SubscriptionModels.kt L114](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/subscription/SubscriptionModels.kt#L114-L120) ·
[SubscriptionModels.kt L255](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/subscription/SubscriptionModels.kt#L255-L277) ·
[SubscriptionClient.kt L133](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/subscription/SubscriptionClient.kt#L133-L155) ·
[SubscriptionScreen.kt L331](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/subscription/SubscriptionScreen.kt#L331-L340) ·
[SubscriptionContracts.swift L92](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/API/SubscriptionContracts.swift#L92-L107) ·
[SubscriptionContracts.swift L237](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/API/SubscriptionContracts.swift#L237-L258) ·
[SubscriptionView.swift L283](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Features/Subscription/SubscriptionView.swift#L283-L300) ·
[RetailModel+Workspace.swift L384](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/App/RetailModel+Workspace.swift#L384-L394)

<a id="B3"></a>

### B3 · Medium · Both · Trading denial messages do not match server codes

*Source review*

The merchant API returns `Licence.Expired`, `Licence.PendingActivation` and restrictions as 403, and `Licence.Busy` as 409. Android matches different `Licensing.*` strings. iOS expects 402 for expiry and interprets 409 as pending. Thus an expired plan resembles a restriction and a busy lock can look like an activation problem. Both lose the optional enforcement flag on a denial.

**Fix and verify** — Decode the public code and optional enforcement flag before using HTTP fallback. Share test payloads for each real denial, unknown codes, throttling and verification outages. Assert both the action shown and its translated label.

Sources — [Errors.Licence.cs L9](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/backend/sankrav-retail/Sankrav.Retail.Application/Common/Errors/Errors.Licence.cs#L9-L26) ·
[BillingController.cs L109](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/backend/sankrav-retail/Sankrav.Retail.Api/Controllers/BillingController.cs#L109-L121) ·
[BillingController.Status.cs L41](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/backend/sankrav-retail/Sankrav.Retail.Api/Controllers/BillingController.Status.cs#L41-L58) ·
[SubscriptionClient.kt L109](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/subscription/SubscriptionClient.kt#L109-L128) ·
[WorkspaceSession.swift L64](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/Session/WorkspaceSession.swift#L64-L71) ·
[MerchantHTTP.swift L37](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/API/MerchantHTTP.swift#L37-L47)

<a id="B4"></a>

### B4 · Medium · Both · Workspace subscription data is accepted for the wrong shop

*Both contract probes*

The iOS workspace accepts an unbound status and authority. Android checks the status shop but accepts a default schema version when missing and does not bind the authority. Local scope checks protect against a user switch during the request. They do not verify the returned payload. Controlled wrong-shop fixtures passed through both clients, including an unsupported authority version. The current backend checks scope. This test demonstrates a client validation gap. It did not show a cross-shop disclosure against the live server.

**Fix and verify** — Require the expected schema, shop ID, coherent verification/expiry timestamps and required fields before publishing. Reuse the stricter onboarding validation. Test mismatched IDs, missing version, a future version and invalid timestamps, with a previously good snapshot in memory.

Sources — [SubscriptionClient.kt L23](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/subscription/SubscriptionClient.kt#L23-L37) ·
[SubscriptionClient.kt L60](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/subscription/SubscriptionClient.kt#L60-L69) ·
[SubscriptionModels.kt L65](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/subscription/SubscriptionModels.kt#L65-L87) ·
[WorkspaceSession.swift L11](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/Session/WorkspaceSession.swift#L11-L37) ·
[SubscriptionContracts.swift L59](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/API/SubscriptionContracts.swift#L59-L80) ·
[MerchantBillingClient.Status.cs L13](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/backend/sankrav-retail/Sankrav.Retail.Infrastructure/Billing/MerchantBillingClient.Status.cs#L13-L42)

<a id="B5"></a>

### B5 · Medium · Both · Another device's pending trial is treated as this device's uncertain submission

*Source review*

The server checks for an existing pending operation **before** inserting the new key. A second device receiving `Trial.OperationPending` therefore owns no operation under its proposed key. Android leaves that key unconfirmed and iOS returns pending. Subsequent lookup of the non-existent key leads to Retry or Uncertain, obscuring the actual shop-wide activation.

**Fix and verify** — Distinguish a definitive rejection from a dropped reply. For this specific conflict reconcile shop status and eligibility without retrying the rejected operation. Keep normal lost-response recovery intact. Run two owners/devices against one pending shop, then apply or reject the first operation. Both devices should converge without another acceptance.

Sources — [TrialActivationConsentStore.cs L27](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/backend/sankrav-retail/Sankrav.Retail.Infrastructure/Billing/TrialActivationConsentStore.cs#L27-L30) ·
[TrialActivationConsentStore.cs L70](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/backend/sankrav-retail/Sankrav.Retail.Infrastructure/Billing/TrialActivationConsentStore.cs#L70-L82) ·
[Trials.kt L78](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/trial/Trials.kt#L78-L99) ·
[Trials.kt L116](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/trial/Trials.kt#L116-L128) ·
[TrialActivation.swift L80](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/Session/TrialActivation.swift#L80-L104)

<a id="B6"></a>

### B6 · Medium · iOS · Pending entitlement can be mislabelled as a role or eligibility failure

*Source review*

When there is no local trial record, a non-owner with PendingActivation or pending synchronization falls through to denied and gets the owner-only message. An owner may see “Already used” while delivery is still pending. Only local receipt recovery drives the pending presentation. Android distinguishes pending in its access evaluation.

**Fix and verify** — Represent pending activation and synchronization directly in the shared iOS status interpretation. Display a bounded refresh path independent of who started the trial. Test a fresh installation, another member and delivery that becomes applied during the session.

Sources — [TrialActivation.swift L14](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/Session/TrialActivation.swift#L14-L33) ·
[TrialActivation.swift L67](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/Session/TrialActivation.swift#L67-L77) ·
[TrialView.swift L34](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Features/Trial/TrialView.swift#L34-L40) ·
[TrialView.swift L55](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Features/Trial/TrialView.swift#L55-L57) ·
[Trials.kt L173](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/trial/Trials.kt#L173-L177)

<a id="B7"></a>

### B7 · Medium · Android · Affiliation polling can stop or return to account selection

*Source review*

The poll is a one-shot job. It ends if the settings panel is open when the timer fires. Closing settings does not restart it. If the service reports Applied, the local billing draft is removed before loading the trial. An immediate preview still reporting AffiliationRequired sends the merchant back to account selection, even if the original operation is propagating.

**Fix and verify** — Retain an applied-but-awaiting-preview state with bounded backoff and an explicit status refresh. Resume pending checks when the panel closes or the app returns to the foreground. Delay projection, open settings across a tick, then close it. Assert one affiliation request and convergence to the offer.

Sources — [RetailModel.kt L145](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/RetailModel.kt#L145-L149) ·
[RetailModel.kt L324](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/RetailModel.kt#L324-L334) ·
[RetailModel.kt L368](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/RetailModel.kt#L368-L370) ·
[RetailModel.kt L398](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/RetailModel.kt#L398-L414) ·
[Affiliations.kt L23](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/trial/Affiliations.kt#L23-L27) ·
[Affiliations.kt L167](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/trial/Affiliations.kt#L167-L182)

<a id="B8"></a>

### B8 · High · Both · A denied affiliation request can trap the shop on an inaccessible account

*Swift probe and source review*

Choose a billing account, then lose access before the request reaches the API. A 403 leaves the saved intent in place. Android reopens the saved request instead of the account list. Swift retains the sending record, presents the interrupted request on refresh and refuses a different action. After a simulated 403, Swift returned the saved action on refresh even when the next selection was a different account creation. The retry screen also omits the proposed action and target.

**Fix and verify** — Distinguish a definitive denial from a lost response. Reconcile any existing request by ID, allow the owner to choose another eligible account after a confirmed refusal and show the exact operation, shop and account before retry. Preserve the original key for uncertain writes. Test revoked billing membership with another eligible account, transport loss, 429 and an accepted request followed by a failed consent read.

Sources — [Errors.Billing.cs L9](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/backend/sankrav-retail/Sankrav.Retail.Application/Common/Errors/Errors.Billing.cs#L9-L19) ·
[MerchantBillingClient.cs L217](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/backend/sankrav-retail/Sankrav.Retail.Infrastructure/Billing/MerchantBillingClient.cs#L217-L221) ·
[Affiliations.kt L23](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/trial/Affiliations.kt#L23-L36) ·
[Affiliations.kt L52](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/trial/Affiliations.kt#L52-L65) ·
[BillingScreen.kt L99](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/trial/BillingScreen.kt#L99-L142) ·
[BillingAffiliation.swift L8](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/Session/BillingAffiliation.swift#L8-L17) ·
[BillingAffiliation.swift L25](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/Session/BillingAffiliation.swift#L25-L57) ·
[AffiliationView.swift L24](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Features/Trial/AffiliationView.swift#L24-L33)

## Customers, suppliers and GST lookup

<a id="P1"></a>

### P1 · High · Both · An uncertain save can create duplicate parties

*Live API and client source*

A lost response after the server commits is handled as an ordinary failed save. A second tap sends a new POST. There is no operation ID on either command. A customer's phone index is nonunique and an unregistered supplier has no GSTIN to trigger the unique index. A counterpart created by the same operation can also be duplicated. On the isolated stack I submitted identical bodies twice per endpoint. Both customer requests and both supplier requests returned HTTP 201. Each list contained two matching records with distinct IDs. This proves the server effect of a resubmission. The network-loss scenario was traced through the client error paths.

**Fix and verify** — Have the API accept a client operation ID scoped to shop, actor and command, plus a payload digest. Persist the original result atomically with both party records and replay that result after rechecking authority. Keep unresolved attempts across restarts. Until that exists, show “Save outcome unknown” and reconcile before offering another creation. Drop the first response after commit for customer, unregistered supplier and dual-role cases. Require one durable result for each requested role.

Sources — [PartyClient.kt L71](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/parties/PartyClient.kt#L71-L88) ·
[PartyClient.kt L112](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/parties/PartyClient.kt#L112-L115) ·
[WorkspaceSession.swift L104](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/Session/WorkspaceSession.swift#L104-L109) ·
[RetailModel+Workspace.swift L321](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/App/RetailModel+Workspace.swift#L321-L328) ·
[AddCustomerCommand.cs L8](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/backend/sankrav-retail/Sankrav.Retail.Application/Features/Customers/Commands/AddCustomer/AddCustomerCommand.cs#L8-L24) ·
[AddSupplierCommand.cs L7](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/backend/sankrav-retail/Sankrav.Retail.Application/Features/Suppliers/Commands/AddSupplier/AddSupplierCommand.cs#L7-L23) ·
[CustomerConfiguration.cs L70](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/backend/sankrav-retail/Sankrav.Retail.Infrastructure/Data/Configurations/CustomerConfiguration.cs#L70-L72) ·
[SupplierConfiguration.cs L77](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/backend/sankrav-retail/Sankrav.Retail.Infrastructure/Data/Configurations/SupplierConfiguration.cs#L77-L80)

<a id="P2"></a>

### P2 · High · Both · Manual entry can silently lose the GST number

*Swift payload probe and source review*

Choose “I have their GST number”, type it and continue manually. Both apps change the step without transferring the lookup text into the saved field. A supplier remains Unregistered by default and the GSTIN input is hidden. For customers, an empty number passes validation and removes the registration type from the payload. The Swift probe encoded no GST fields despite the affirmative choice and populated lookup text. A previous form value can also survive a later manual attempt.

**Fix and verify** — Carry the normalized input into the manual form, require explicit confirmation of registration type and clear incompatible fields on changing the choice. Keep UIN and overseas paths distinct. Test manual entry after a failed lookup, a changed number and an empty number. Assert the final serialized payload and read the saved record back.

Sources — [CustomersScreen.kt L223](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/parties/CustomersScreen.kt#L223-L232) ·
[SuppliersScreen.kt L230](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/parties/SuppliersScreen.kt#L230-L240) ·
[CustomersView.swift L187](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Features/Parties/CustomersView.swift#L187-L194) ·
[SuppliersView.swift L191](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Features/Parties/SuppliersView.swift#L191-L201) ·
[PartyModels.kt L341](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/parties/PartyModels.kt#L341-L345) ·
[PartyModels.kt L447](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/parties/PartyModels.kt#L447-L460) ·
[PartyContracts.swift L252](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/API/PartyContracts.swift#L252-L260) ·
[PartyContracts.swift L303](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/API/PartyContracts.swift#L303-L328)

<a id="P3"></a>

### P3 · Medium · Both · Edits can submit a stale GST lookup receipt

*Source review*

After lookup A, edit the final GSTIN to B or switch to unregistered/overseas. The original lookup ID is still sent and can leave “fetched” visible. The server explicitly compares the stored GSTIN to the submitted one and reports an expired lookup on mismatch. Inferred state and PAN also stick after a correction because they are only inferred when blank.

**Fix and verify** — Bind the receipt to the normalized number and party type. On a mismatch clear the receipt and fetched status, refresh only derived fields and offer a fresh lookup or explicit manual confirmation. Exercise A → B with different PAN/state and registered → overseas, including a late response for A.

Sources — [CustomersScreen.kt L305](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/parties/CustomersScreen.kt#L305-L344) ·
[SuppliersScreen.kt L405](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/parties/SuppliersScreen.kt#L405-L430) ·
[CustomersView.swift L227](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Features/Parties/CustomersView.swift#L227-L270) ·
[SuppliersView.swift L315](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Features/Parties/SuppliersView.swift#L315-L338) ·
[PartyModels.kt L401](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/parties/PartyModels.kt#L401-L411) ·
[PartyModels.kt L447](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/parties/PartyModels.kt#L447-L467) ·
[PartyContracts.swift L324](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/API/PartyContracts.swift#L324-L354) ·
[PartyCreation.cs L32](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/backend/sankrav-retail/Sankrav.Retail.Application/Features/Parties/PartyCreation.cs#L32-L44)

<a id="P4"></a>

### P4 · Medium · iOS · Phone, credit and tax validation diverge from the API

*Swift and live API checks*

The Swift probe rejected `1234567` and zero credit days, accepted `abc1234567890` as a customer number and accepted `abc` for a supplier without a customer counterpart. Live API checks accepted the seven-digit number with zero days and rejected both malformed examples with HTTP 400. The API accepts an optional leading plus and 7–15 ASCII digits, and terms from 0 through 365. A blank term and zero days have different meanings. Swift also skips the state comparison for UIN and checks PAN syntax without matching it to the supplier GSTIN.

**Fix and verify** — Align the Swift checks with the server and use one shared boundary fixture for both platforms. Include empty optional supplier phone, 6/7/15/16 digits, pasted punctuation, non-ASCII numerals, null/0/365/366 days, mismatched UIN state and a valid-shaped but wrong PAN. Keep the API authoritative.

Sources — [GSTRegistration.swift L41](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/GSTRegistration.swift#L41-L44) ·
[PartyContracts.swift L252](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/API/PartyContracts.swift#L252-L295) ·
[AddCustomerCommandValidator.cs L19](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/backend/sankrav-retail/Sankrav.Retail.Application/Features/Customers/Commands/AddCustomer/AddCustomerCommandValidator.cs#L19-L26) ·
[AddCustomerCommandValidator.cs L66](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/backend/sankrav-retail/Sankrav.Retail.Application/Features/Customers/Commands/AddCustomer/AddCustomerCommandValidator.cs#L66-L70) ·
[AddSupplierCommandValidator.cs L19](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/backend/sankrav-retail/Sankrav.Retail.Application/Features/Suppliers/Commands/AddSupplier/AddSupplierCommandValidator.cs#L19-L26) ·
[CustomerGstRegistration.cs L53](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/backend/sankrav-retail/Sankrav.Retail.Domain/ValueObjects/CustomerGstRegistration.cs#L53-L55) ·
[SupplierGstProfile.cs L72](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/backend/sankrav-retail/Sankrav.Retail.Domain/ValueObjects/SupplierGstProfile.cs#L72-L80)

<a id="P5"></a>

### P5 · Medium · Both · Edits made while saving can disappear

*Source review*

The footer disables its buttons while saving, but fields and the header back action remain interactive. On Android, the general busy flag excludes party writes. The request captures the earlier draft. An ordinary edit leaves the generation unchanged, so success closes the editor and clears the newer values. Leaving and reopening also resets the shared submitting flag while the earlier write can still complete.

**Fix and verify** — Separate lookup, create and list states per editor. Freeze the submitted version or preserve subsequent edits as a separate dirty draft. Show the pending result when navigating away. Delay the POST, edit a phone number, go back, reopen and complete the old request. Verify visible data, pending state and submission count.

Sources — [CustomersScreen.kt L194](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/parties/CustomersScreen.kt#L194-L210) ·
[RetailScreen.kt L137](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/RetailScreen.kt#L137-L142) ·
[WorkspaceController.kt L117](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/WorkspaceController.kt#L117-L131) ·
[WorkspaceController.kt L277](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/WorkspaceController.kt#L277-L330) ·
[CustomersView.swift L151](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Features/Parties/CustomersView.swift#L151-L169) ·
[PartyFormChromeView.swift L149](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Features/Parties/PartyFormChromeView.swift#L149-L169) ·
[RetailModel+Workspace.swift L275](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/App/RetailModel+Workspace.swift#L275-L325) ·
[RetailModel+Workspace.swift L343](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/App/RetailModel+Workspace.swift#L343-L376)

<a id="P6"></a>

### P6 · Medium · Both · Full directories are loaded, filtered and laid out eagerly

*Source review*

The apps fetch complete arrays. Android iterates every card inside a scrolling column or custom grid. SwiftUI uses a regular stack or custom layout measuring every subview. Each search edits the local filter, and Swift evaluates the filtered property multiple times per render. This is a scaling risk. No physical-device latency was inferred from the source.

**Fix and verify** — Use the existing paged directory endpoints with typed search parameters, cancellable reads and revision checks. Android's current URL allowlist also needs to support these queries. Use stable IDs with lazy lists/grids and retain search and scroll state. Measure first render, peak memory and search latency on small and large synthetic directories, including a create during a page load.

Sources — [PartyClient.kt L42](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/parties/PartyClient.kt#L42-L46) ·
[MerchantApi.kt L134](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/core/api/MerchantApi.kt#L134-L139) ·
[WorkspaceSession.swift L75](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/Session/WorkspaceSession.swift#L75-L81) ·
[CustomersScreen.kt L70](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/parties/CustomersScreen.kt#L70-L115) ·
[SuppliersScreen.kt L69](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/parties/SuppliersScreen.kt#L69-L119) ·
[CustomersView.swift L18](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Features/Parties/CustomersView.swift#L18-L55) ·
[SuppliersView.swift L18](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Features/Parties/SuppliersView.swift#L18-L56) ·
[RetailDesignSystem.swift L42](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Theme/RetailDesignSystem.swift#L42-L64) ·
[CustomersController.cs L53](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/backend/sankrav-retail/Sankrav.Retail.Api/Controllers/CustomersController.cs#L53-L68) ·
[SuppliersController.cs L77](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/backend/sankrav-retail/Sankrav.Retail.Api/Controllers/SuppliersController.cs#L77-L89)

<a id="P7"></a>

### P7 · Medium · Both · Party operations ignore retry deadlines

*Source review*

A lookup can return a retry interval in its response or via HTTP. Android constructs a deadline but the workspace displays only the message. iOS converts it to an error key. Neither party submission path consults that deadline. Repeated taps can send calls during the cooldown.

**Fix and verify** — Track the server deadline by scope and operation, disable just that action and show when it is available again. Keep manual entry available. Use a fake clock for both a 429 and a successful response with `retryAfterSeconds`. Assert no early request across navigation and resize.

Sources — [PartyClient.kt L62](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/parties/PartyClient.kt#L62-L66) ·
[WorkspaceController.kt L239](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/WorkspaceController.kt#L239-L264) ·
[PartyGstStepView.kt L203](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/parties/PartyGstStepView.kt#L203-L213) ·
[WorkspaceSession.swift L92](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/Session/WorkspaceSession.swift#L92-L97) ·
[RetailModel+Workspace.swift L195](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/App/RetailModel+Workspace.swift#L195-L207) ·
[RetailModel+Workspace.swift L397](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/App/RetailModel+Workspace.swift#L397-L413)

<a id="P8"></a>

### P8 · Low · Android · Party balances use binary floating point

*Source review*

The directory decodes monetary values as `Double` and rounds after multiplying by 100. At large magnitudes adjacent paise collapse, unlike the dashboard's decimal handling. This is a display precision risk. The write-side credit parser already uses exact paise.

**Fix and verify** — Decode decimal text directly into checked decimal amounts, then format at the intended scale. Compare with Swift Decimal for ordinary amounts, negative balances, the allowed maximum and large aggregate values. Reject invalid numbers rather than silently treating them as zero.

Sources — [PartyModels.kt L26](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/parties/PartyModels.kt#L26-L61) ·
[PartyModels.kt L471](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/parties/PartyModels.kt#L471-L477) ·
[PartyContracts.swift L8](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/API/PartyContracts.swift#L8-L43) ·
[GstRegistration.kt L40](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/core/GstRegistration.kt#L40-L47)

## Dashboard and reporting

<a id="D1"></a>

### D1 · High · Both · Negative revenue becomes zero

*Source review*

The server subtracts returns and cancellations from gross sales. With ₹100 sold and ₹150 returned, the API produces −₹50. Both clients clamp revenue to zero **before** building the selected-day readout. The merchant sees ₹0 even in the text. This affects the comparison chart, independently of the period total.

**Fix and verify** — Keep the signed value through the readout and accessibility label. Draw bars on either side of a zero baseline. Test negative-only, mixed, zero and cancellation-only days against the API series.

Sources — [GetDashboardQueryHandler.cs L241](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/backend/sankrav-retail/Sankrav.Retail.Application/Features/Dashboard/Queries/GetDashboard/GetDashboardQueryHandler.cs#L241-L259) ·
[DashboardChartCard.kt L115](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/dashboard/DashboardChartCard.kt#L115-L148) ·
[DashboardChartCardView.swift L21](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Features/Dashboard/DashboardChartCardView.swift#L21-L40) ·
[DashboardChartCardView.swift L86](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Features/Dashboard/DashboardChartCardView.swift#L86-L110)

<a id="D2"></a>

### D2 · High · Both · Gross profit can show a net profit comparison

*Both model probes*

The API deliberately returns a null change when the previous gross profit was zero. Both clients then fall back to net profit change. Kotlin and Swift probes with gross profit 123, null gross change and net change −35 returned 123 and −35%. The card is labelled gross trading profit. The percentage belongs to a different metric.

**Fix and verify** — Choose the metric and its comparison together. When gross economics exist and the delta is null, show “No comparison” or omit the percentage. If supporting legacy net-only data, label it explicitly. Test zero previous gross profit with nonzero previous net profit and the inverse.

Sources — [GetDashboardQueryHandler.cs L153](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/backend/sankrav-retail/Sankrav.Retail.Application/Features/Dashboard/Queries/GetDashboard/GetDashboardQueryHandler.cs#L153-L177) ·
[GetDashboardQueryHandler.cs L231](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/backend/sankrav-retail/Sankrav.Retail.Application/Features/Dashboard/Queries/GetDashboard/GetDashboardQueryHandler.cs#L231-L238) ·
[DashboardModels.kt L125](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/dashboard/DashboardModels.kt#L125-L129) ·
[DashboardContracts.swift L117](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/API/DashboardContracts.swift#L117-L123) ·
[DashboardCards.kt L102](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/dashboard/DashboardCards.kt#L102-L128) ·
[DashboardCardsView.swift L74](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Features/Dashboard/DashboardCardsView.swift#L74-L101)

<a id="D3"></a>

### D3 · High · Both · Unavailable data looks like a real zero balance

*Both decoder probes and source review*

On first load and after an initial fetch failure the views construct an empty overview and still render the financial cards and feeds. A warning or progress bar can sit beside fabricated zeros. Even a successful empty JSON object decodes to zero gross profit in the Swift probe. Android also converts malformed decimal text to zero.

**Fix and verify** — Model loading, failure, valid empty and loaded states separately. Require the contract's core fields and valid decimals. Render unknown values as unavailable, preserve genuine zeroes and label cached data with the range and time it belongs to. Test a delayed response, an offline first load, an empty object, an invalid amount and a genuine no-sales day.

Sources — [DashboardScreen.kt L361](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/dashboard/DashboardScreen.kt#L361-L386) ·
[DashboardScreen.kt L425](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/dashboard/DashboardScreen.kt#L425-L433) ·
[DashboardLedgerBodyView.swift L29](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Features/Dashboard/DashboardLedgerBodyView.swift#L29-L39) ·
[DashboardLedgerBodyView.swift L94](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Features/Dashboard/DashboardLedgerBodyView.swift#L94-L103) ·
[DashboardModels.kt L40](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/dashboard/DashboardModels.kt#L40-L47) ·
[DashboardContracts.swift L149](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/API/DashboardContracts.swift#L149-L172) ·
[DashboardDto.cs L5](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/backend/sankrav-retail/Sankrav.Retail.Application/Features/Dashboard/DTOs/DashboardDto.cs#L5-L29)

<a id="D4"></a>

### D4 · Medium · Both · Invalid custom dates leave stale results or a stuck spinner

*Swift model probe and source review*

Start a valid request, then put From after To or choose more than 90 inclusive days. Android skips the new load, so the earlier job can still publish into the invalid selection. iOS cancels the task and returns before resetting loading. The cancelled task refuses to update the flag. The Swift probe finished with loading true, no range warning and no overview. Both views warn only for an excessive forward span. The previous overview can also remain under a different period after a failed load.

**Fix and verify** — Cancel and invalidate the old request on every range change, clear loading on invalid input, explain both invalid cases and bind each result to its exact range. Delay the old response, enter reversed and 91-day ranges, then correct to 90 days. Only the last valid range should render.

Sources — [DashboardModels.kt L337](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/dashboard/DashboardModels.kt#L337-L362) ·
[RetailModel.kt L373](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/RetailModel.kt#L373-L394) ·
[DashboardPeriodBar.kt L181](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/dashboard/DashboardPeriodBar.kt#L181-L202) ·
[RetailModel.swift L277](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/App/RetailModel.swift#L277-L286) ·
[RetailModel.swift L306](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/App/RetailModel.swift#L306-L333) ·
[DashboardContracts.swift L205](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/API/DashboardContracts.swift#L205-L208) ·
[DashboardPeriodBarView.swift L93](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Features/Dashboard/DashboardPeriodBarView.swift#L93-L110)

<a id="D5"></a>

### D5 · Medium · Both · Presets shift with the device time zone

*Swift time-zone probe and source review*

At 2026-12-14 19:00 UTC, the Swift seven-day range ended on December 14 in Los Angeles and December 15 in Kolkata. Android also uses device-local today. Explicit dates override the merchant API's business date default, so travel can omit a shop's latest day.

**Fix and verify** — Use the business zone already supplied on the membership to derive presets and sale display dates, or ask the server to resolve presets. Keep custom date-only values stable. Test the same instant on either side of midnight in the shop and device zones.

Sources — [RetailModel.kt L373](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/RetailModel.kt#L373-L385) ·
[DashboardModels.kt L286](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/dashboard/DashboardModels.kt#L286-L290) ·
[DashboardContracts.swift L222](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/API/DashboardContracts.swift#L222-L264) ·
[RetailModel.swift L261](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/App/RetailModel.swift#L261-L269) ·
[GetDashboardQueryHandler.cs L49](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/backend/sankrav-retail/Sankrav.Retail.Application/Features/Dashboard/Queries/GetDashboard/GetDashboardQueryHandler.cs#L49-L52) ·
[AuthResult.cs L28](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/backend/sankrav-retail/Sankrav.Retail.Application/Features/Auth/DTOs/AuthResult.cs#L28-L35)

<a id="D6"></a>

### D6 · Low · Both · Urgent alerts can be pushed off the first page

*Source review*

Both clients concatenate low-stock, expiry and purchase-order lists without considering the returned priority. Five low-stock rows of priority 2 displace an expiring-today row of priority 0. Unknown alert types disappear.

**Fix and verify** — Confirm intended ordering with product. Sort by priority first with a stable tie-breaker and retain a safe fallback for unknown types. Test mixed priorities across the five-row page boundary.

Sources — [DashboardModels.kt L225](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/dashboard/DashboardModels.kt#L225-L229) ·
[DashboardContracts.swift L268](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/API/DashboardContracts.swift#L268-L271) ·
[GetDashboardQueryHandler.cs L292](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/backend/sankrav-retail/Sankrav.Retail.Application/Features/Dashboard/Queries/GetDashboard/GetDashboardQueryHandler.cs#L292-L332)

## Adaptive layouts, navigation and accessibility

<a id="U1"></a>

### U1 · Medium · Both · Customer editing loses its insertion point when the layout changes

*Both rendered editor probes*

With “sample” and the caret at offset 2, the Android probe widened from 360 to 960 dp. Typing X produced “sampleX” instead of “saXmple”. A hosted SwiftUI probe resized from 360 to 1024 points and back. The name survived, but the native field instance changed and selection moved from offset 3 to 0 in each direction. The existing login cursor test passed in the same run. The party screens switch between different view trees instead of moving the same fields. The model retains strings, but field-local selection, focus, picker and scroll state have shorter lifetimes. The supplier forms use a similar structure. The customer test does not prove every field fails.

**Fix and verify** — Use one adaptive layout with stable field identities, or lift selection, focus and scroll anchors above the layout split. The existing onboarding layouts offer a pattern. Repeat compact → expanded → compact and the reverse while editing customer and supplier forms, with an open picker, validation issue and pending request. Assert text, insertion position, focus and one submission.

Sources — [CustomersScreen.kt L193](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/parties/CustomersScreen.kt#L193-L210) ·
[CustomersScreen.kt L239](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/parties/CustomersScreen.kt#L239-L294) ·
[SuppliersScreen.kt L200](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/parties/SuppliersScreen.kt#L200-L216) ·
[Input.kt L59](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/core/ui/Input.kt#L59-L78) ·
[CustomersView.swift L197](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Features/Parties/CustomersView.swift#L197-L223) ·
[SuppliersView.swift L203](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Features/Parties/SuppliersView.swift#L203-L225) ·
[TouchTextField.swift L30](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Theme/TouchTextField.swift#L30-L51) ·
[LayoutTests.swift L20](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetailTests/LayoutTests.swift#L20-L41)

<a id="U2"></a>

### U2 · Medium · iOS · The compact dashboard can ignore a reserved screen region

*Source review*

When an obstruction leaves one usable pane, the geometry helper returns a reduced form rectangle and no sidebar. The expanded branch places its content in the calculated rectangle. The compact branch omits that placement and can fill the container. For example, a 40-point horizontal division centered in a 1024 × 760 window yields two 360-point-high panes. Neither qualifies for the 390-point sidebar height, so the compact branch can span the division. The existing test checks only the helper's rectangles.

**Fix and verify** — Place the compact shell inside the selected form rectangle as well. Test the rendered tab bar, primary action and editor bounds against horizontal, vertical and corner exclusions, then verify on hardware. This finding comes from the layout code. Physical-device behavior remains unverified.

Sources — [AdaptiveRegions.swift L16](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Theme/AdaptiveRegions.swift#L16-L26) ·
[MerchantStyle.swift L63](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Theme/MerchantStyle.swift#L63-L65) ·
[DashboardView.swift L29](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/App/DashboardView.swift#L29-L45) ·
[LayoutTests.swift L188](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetailTests/LayoutTests.swift#L188-L203)

<a id="U3"></a>

### U3 · Medium · Both · Chart and period controls can be too small to use independently

*Source review*

Both charts force up to ten day buttons inline regardless of width. Ten independent 44-point targets need 440 points before gaps, and ten 48-dp targets need 480 dp. A 360-wide phone cannot supply that space. The period selector also uses a 36-unit minimum with one-line labels. Day buttons expose a date but omit a complete spoken value and selected-state description.

**Fix and verify** — Compute how many bars fit at the actual width and text scale. Scroll when necessary, use full-size interactive wrappers and announce date, signed amounts and selection. Check actual touch bounds, overlap and VoiceOver/TalkBack output for 7, 10 and 30 points at compact width in long locales.

Sources — [DashboardChartCard.kt L184](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/dashboard/DashboardChartCard.kt#L184-L224) ·
[DashboardChartCard.kt L246](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/dashboard/DashboardChartCard.kt#L246-L298) ·
[DashboardChartCardView.swift L117](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Features/Dashboard/DashboardChartCardView.swift#L117-L146) ·
[DashboardChartCardView.swift L175](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Features/Dashboard/DashboardChartCardView.swift#L175-L207) ·
[DashboardPeriodBar.kt L65](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/dashboard/DashboardPeriodBar.kt#L65-L85) ·
[DashboardPeriodBarView.swift L10](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Features/Dashboard/DashboardPeriodBarView.swift#L10-L30) ·
[RetailTheme.kt L49](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/theme/RetailTheme.kt#L49-L64) ·
[MerchantStyle.swift L31](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Theme/MerchantStyle.swift#L31-L34)

<a id="U4"></a>

### U4 · Medium · Both · A localized interface still shows English operational messages

*Source review*

The catalogs match, but the dashboard renders the server's English title and message verbatim. Date formatters force English and unregistered supplier cards can display raw enum text. The cards bypass translation checks. This affects instructions such as which stock or purchase order needs action.

**Fix and verify** — Return an alert code with structured parameters and localize the sentence on each device. Keep merchant-entered names verbatim. Map known registration enums to existing resources, provide an unknown fallback and format display dates with the selected language while retaining the business zone. Check all nine locales with real alert shapes and an unregistered supplier.

Sources — [GetDashboardQueryHandler.cs L292](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/backend/sankrav-retail/Sankrav.Retail.Application/Features/Dashboard/Queries/GetDashboard/GetDashboardQueryHandler.cs#L292-L332) ·
[DashboardFeeds.kt L103](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/dashboard/DashboardFeeds.kt#L103-L115) ·
[DashboardFeedsView.swift L65](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Features/Dashboard/DashboardFeedsView.swift#L65-L86) ·
[SuppliersScreen.kt L183](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/parties/SuppliersScreen.kt#L183-L185) ·
[SuppliersView.swift L96](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Features/Parties/SuppliersView.swift#L96-L128) ·
[SubscriptionModels.kt L15](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/subscription/SubscriptionModels.kt#L15-L17) ·
[DashboardContracts.swift L369](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/API/DashboardContracts.swift#L369-L374)

<a id="U5"></a>

### U5 · Medium · Both · Navigation advertises unavailable actions and inconsistent manager access

*Source review*

The dashboard promotes New sale and operational shortcuts, yet only the dashboard, parties and subscription have corresponding native workspace screens. Other destinations lead to an unavailable page. The expired-plan copy directs owners to a Trial & plans tab missing from the native subscription screen. Android includes GST and Tally entries for managers. iOS restricts both to owners. The API permits manager access to some reads while reserving particular actions for owners.

**Fix and verify** — Hide or explicitly disable unfinished destinations and use actionable native copy. Define a common role-by-destination fixture, distinguishing read access from privileged writes. Walk every visible tab, menu item and alert action for each role in both layouts. Deferred selling itself is tracked separately below.

Sources — [RetailScreen.kt L182](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/RetailScreen.kt#L182-L210) ·
[DashboardScreen.kt L290](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/dashboard/DashboardScreen.kt#L290-L300) ·
[DashboardView.swift L192](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/App/DashboardView.swift#L192-L211) ·
[DashboardView.swift L271](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/App/DashboardView.swift#L271-L282) ·
[DashboardMenu.kt L104](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/dashboard/DashboardMenu.kt#L104-L110) ·
[DashboardNavigation.swift L64](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/App/DashboardNavigation.swift#L64-L69) ·
[TallyExportsController.cs L16](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/backend/sankrav-retail/Sankrav.Retail.Api/Controllers/TallyExportsController.cs#L16) ·
[Gstr3bAccess.cs L69](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/backend/sankrav-retail/Sankrav.Retail.Application/Features/GstReturns/Gstr3b/Gstr3bAccess.cs#L69-L71) ·
[GstReturnTransitionRunner.cs L378](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/backend/sankrav-retail/Sankrav.Retail.Application/Features/GstReturns/Periods/Services/GstReturnTransitionRunner.cs#L378-L391)

<a id="U6"></a>

### U6 · Medium · Both · Unsubmitted business drafts do not survive process recreation consistently

*Source review*

Android persists the first-shop draft after a delay, but keeps party drafts in the ViewModel. iOS persists an attempt only once Create is invoked. Unsubmitted shop and party drafts reside on the observable model. A process restart during data entry therefore loses work, even though a simple resize may appear correct.

**Fix and verify** — Separate recoverable draft data from submitted operations. Save minimal encrypted, versioned drafts scoped by installation, user and shop, flush at background transitions, restore only after reauthorization and clear on explicit discard or confirmed save. Exclude passwords and verification codes. Test process kill before submission, user switch and restore, followed by a single explicit submit.

Sources — [RetailModel.kt L276](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/RetailModel.kt#L276-L287) ·
[FirstShop.kt L35](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/shops/FirstShop.kt#L35-L49) ·
[RetailState.kt L52](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/RetailState.kt#L52-L64) ·
[RetailModel.swift L24](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/App/RetailModel.swift#L24-L36) ·
[ShopContracts.swift L110](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/API/ShopContracts.swift#L110-L118) ·
[PartyContracts.swift L177](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/API/PartyContracts.swift#L177-L191)

## Tests, diagnostics and distribution

<a id="Q1"></a>

### Q1 · High · Android · The large-text assertion fails the required mobile gate

*Emulators and CI*

Both stock device suites failed `SnapshotTest.everyLocaleAllowsLargeTextAndFullHitAreas`. The same assertion failed in [CI on Android 33](https://github.com/chanakya-net/Sankrav.Retail/actions/runs/49324330837/job/151776099351) and [CI on Android 37.2](https://github.com/chanakya-net/Sankrav.Retail/actions/runs/49324330837/job/151776099305). At 2× text size, SegmentedChoice falls back to FilterChip for System, Dark and Light. On API 33 the English System chip measured 369 × 95 px, below the 125 px minimum with tolerance. Its reported touch height was 126 px. The test uses layout size for the minimum and layout bounds for overlap. That result alone does not establish a missed tap.

**Fix and verify** — The change tested in isolation was `modifier = Modifier.heightIn(min = Scale.target)` on the shared `FilterChip`. In a disposable copy this passed all 18 existing tests on both images. The API 37.2 run also included the new cursor probe, which failed separately as described in [U1](#U1). Also check the effective touch area, spacing and edge taps with clipped/scrolling items brought into view. Simply replacing the size assertion with expanded touch bounds let the deliberate 20-dp negative fixture through in an experiment. Retain separate tests for layout footprint, hit area, overlap and clipping.

Sources — [ControlGallery.kt L31](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/core/ui/ControlGallery.kt#L31-L35) ·
[Controls.kt L176](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/core/ui/Controls.kt#L176-L210) ·
[Controls.kt L230](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/core/ui/Controls.kt#L230-L258) ·
[SnapshotTest.kt L147](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/androidTest/java/com/sankrav/retail/SnapshotTest.kt#L147-L165) ·
[SnapshotTest.kt L168](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/androidTest/java/com/sankrav/retail/SnapshotTest.kt#L168-L186) ·
[SnapshotTest.kt L210](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/androidTest/java/com/sankrav/retail/SnapshotTest.kt#L210-L218) ·
[mobile.yml L172](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/.github/workflows/mobile.yml#L172-L184)

<a id="Q2"></a>

### Q2 · Medium · Both · Snapshot checks miss broken workspace layouts

*Source review*

Android captures the onboarding/gallery pages, checks a login background pixel and writes PNGs. iOS checks dimensions, byte count, selected controls and scroll progress. Images can change materially and still pass. The editor tests cover model generations, and existing resize tests cover login and dashboard state, but they do not exercise an active customer or supplier cursor across the layout split. U1 demonstrates the gap.

**Fix and verify** — Add rendered transition tests for both editors and subscription, delayed writes, keyboard and open pickers. Introduce reviewed reference images or targeted assertions for critical elements with locale-appropriate tolerances. Deliberately move a footer off screen, truncate a label and reset a selection to prove each check catches its case.

Sources — [SnapshotTest.kt L73](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/androidTest/java/com/sankrav/retail/SnapshotTest.kt#L73-L83) ·
[SnapshotTest.kt L131](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/androidTest/java/com/sankrav/retail/SnapshotTest.kt#L131-L145) ·
[SnapshotTest.kt L234](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/androidTest/java/com/sankrav/retail/SnapshotTest.kt#L234-L243) ·
[MilestoneSnapshotTests.swift L98](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetailTests/MilestoneSnapshotTests.swift#L98-L129) ·
[DashboardTests.swift L120](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetailTests/DashboardTests.swift#L120-L152) ·
[WorkspaceFeaturesTests.swift L408](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetailTests/WorkspaceFeaturesTests.swift#L408-L441) ·
[DashboardNavigationTest.kt L163](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/androidTest/java/com/sankrav/retail/DashboardNavigationTest.kt#L163-L168)

<a id="Q3"></a>

### Q3 · Medium · Android · Main-thread violations only produce logs

*Source review*

Debug policy enables disk and network detection with a log penalty. The connected gate parses JUnit XML and the emulator runner does not fail on StrictMode reports. The flag by itself cannot enforce the project's responsiveness rule. No measured user-facing slowdown is claimed here.

**Fix and verify** — Install a test-owned listener early enough to cover startup, collect only safe categories and fail on app-owned violations. Add a deterministic test-only blocking call as a negative control. Run login, appearance changes and dashboard startup. Keep performance measurements on release hardware separate.

Sources — [MainActivity.kt L43](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/MainActivity.kt#L43-L60) ·
[emulator.sh L24](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/scripts/quality/mobile/android/emulator.sh#L24-L34) ·
[reports.py L61](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/scripts/quality/mobile/android/reports.py#L61-L95) ·
[PLAN.md L275](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/PLAN.md#L275-L276)

<a id="Q4"></a>

### Q4 · Medium · Both · The workspace tests can pass with the wrong wire contract

*Source review*

The Swift paid-dashboard test helper queues a nested `summary` and `salesTrend`, while the API emits top-level totals and `salesTrendSeries`. Defaults mask the mismatch. It also supplies authority without verification or expiry. Both platforms launch dashboard and subscription reads concurrently. A positional response queue makes these tests sensitive to scheduling. Shared mobile checks do not run the opt-in live onboarding flows.

**Fix and verify** — Build sanitized shared fixtures from the current merchant response types. Match fake traffic by method, path and query and assert all expected calls occurred. Decode the same dashboard, party, status, authority and problem fixtures on both clients, including deliberately malformed cases. Run a disposable live smoke test when contracts change.

Sources — [WorkspaceFeaturesTests.swift L370](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetailTests/WorkspaceFeaturesTests.swift#L370-L405) ·
[DashboardDto.cs L5](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/backend/sankrav-retail/Sankrav.Retail.Application/Features/Dashboard/DTOs/DashboardDto.cs#L5-L29) ·
[IShopTradingAuthorityReader.cs L11](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/backend/sankrav-retail/Sankrav.Retail.Application/Common/Licensing/IShopTradingAuthorityReader.cs#L11-L12) ·
[TestMerchant.swift L29](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetailTests/TestMerchant.swift#L29-L49) ·
[RetailModel.swift L396](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/App/RetailModel.swift#L396-L403) ·
[RetailModel.kt L324](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/RetailModel.kt#L324-L330) ·
[check.sh L42](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/check.sh#L42-L50)

<a id="Q5"></a>

### Q5 · Medium · Both · Live recovery tests can succeed through test-only reauthentication

*Source review*

After a lost shop reply, the Android harness can call password login again and the iOS test can do the same. The real clients do not retain the password for this purpose. Successful tests establish single creation and eventual recovery, but do not establish the prompts, number of sign-ins or recovery path a merchant actually sees.

**Fix and verify** — Record a safe count of login attempts and which recovery branch ran. Add a model or UI test that handles a committed shop, rejected stale token and explicit user sign-in. Keep the existing one-POST proxy assertions. Exercise browser cancellation and second-device completion separately.

Sources — [MerchantIntegrationTest.kt L82](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/testMerchant/java/com/sankrav/retail/MerchantIntegrationTest.kt#L82-L102) ·
[MerchantIntegrationTests.swift L88](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetailTests/MerchantIntegrationTests.swift#L88-L108) ·
[lost-replies.mjs L10](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/verification/lost-replies.mjs#L10-L48) ·
[live-onboarding.mjs L160](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/verification/live-onboarding.mjs#L160-L184)

<a id="Q6"></a>

### Q6 · Medium · Both · Successful packaging does not validate the distribution endpoint

*Local build outputs*

The default Android production artifact was configured for the reserved `production.invalid` host and the iOS Release application had an empty merchant URL. These are intentional safe defaults for CI. Current packaging checks can succeed without a usable endpoint. A build promoted without private configuration would fail at first network use.

**Fix and verify** — Keep generic CI builds possible. In the distribution job require the intended environment's approved HTTPS origin, API path, identity and signing configuration, then inspect the final signed artifact and run a non-mutating connectivity smoke test. Add negative tests for empty, placeholder and wrong-environment settings. Keep deployment values out of source and logs.

Sources — [build.gradle.kts L9](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/build.gradle.kts#L9-L14) ·
[build.gradle.kts L43](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/build.gradle.kts#L43-L52) ·
[project.yml L47](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/project.yml#L47-L57) ·
[MerchantHTTP.swift L87](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/API/MerchantHTTP.swift#L87-L102) ·
[reports.py L199](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/scripts/quality/mobile/android/reports.py#L199-L222) ·
[check.sh L49](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/check.sh#L49-L66)

<a id="limits"></a>

## Verification limits and remaining release work

- **Offline invoicing is explicitly deferred.** The [Android restriction and exact-unit helper](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/main/java/com/sankrav/retail/features/offline/OfflineReadiness.kt) and [iOS equivalent](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetail/Core/Offline/InvoicePrerequisites.swift) keep issuance disabled. The [release plan](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/PLAN.md#5-offline-billing-is-a-launch-requirement) still requires authorized provisioning, durable number allocation, issuance, PDF handover, interruption recovery and exactly-once synchronization. These are release prerequisites outside the 46 findings.
- **Physical-device qualification remains open.** Simulated widths and instrumented editors do not prove real display transfer, suspension, hinge behavior, screen-reader focus or low-memory performance. Use the [device matrix](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/verification/README.md#hardware-and-release-checks) for Android foldables, iPhone Duo, phones and tablets, including iPad. No store size, battery, crash-rate or performance claim is made here.
- **Distribution and operations remain open.** Verify signing, private endpoints, store declarations, privacy coverage for newly collected party and credit fields, and the operator process for identity deletion. The [current deletion flow](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/architecture_doc/architecture.md#identity-review) records a request. Erasure, statutory retention decisions and operator sign-off were outside the test.
- **Coverage limits.** The live stack used synthetic data, relaxed development limits, local fixture licensing and manual GST entry. External GST lookup, real SMS delivery, production throttling, payments, production licensing transitions and the full role/device matrix were not exercised. Code review and the successful cases cannot prove absence of other defects.

## Reproducing the main checks

Use the pinned revision and the [mobile setup instructions](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/README.md). Run the three checks independently. For device tests, select a disposable emulator with no saved merchant session and run once per image.

```sh
bun run check:mobile
bun run check:android
bun run check:ios
(cd src/mobile/android && ./gradlew :app:connectedDevelopmentDebugAndroidTest)
python3 scripts/quality/mobile/android/reports.py connected
```

For live verification, follow the [isolated stack instructions](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/README.md#live-acceptance-on-a-disposable-stack). These tests create synthetic users and shops. Use independent development ports, local mail capture and a test trial policy. Run the browser journey and each platform with and without `--gst --interrupt`. For the extra regression probes, use the scenarios under each finding with the existing [Android harness](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/android/app/src/test/java/com/sankrav/retail/MerchantHarness.kt) and [Swift test transport](https://github.com/chanakya-net/Sankrav.Retail/blob/c47a33b5cdb9b6277bc0af90564ee87aa969d742/src/mobile/ios/SankravRetailTests/TestMerchant.swift). Keep credentials and verification links out of diagnostics.
