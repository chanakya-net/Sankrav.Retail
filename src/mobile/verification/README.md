# Onboarding verification

Use the [mobile commands](../README.md) from the repository root. Run both native checks on the same revision.
Record separate results even when one platform fails. The local stack is only for synthetic data.

## Local service checks

| Exercise | Required observation |
|---|---|
| Sign up with an email address | Open the captured link in a separate browser, choose credentials and return to native login. A browser session must never authenticate a native app. |
| Request a password reset | Cancel the handoff, reopen the link on another device, complete it and confirm the previous credential and consumed link are refused. |
| First shop without GST | Create one shop from a new account. Verify the saved tax profile and active membership after a new login. |
| First shop with GST | Use the synthetic manual entry mode. Verify the returned registration, regime and shop. Exercise lookup expiry and permission errors through contract tests. |
| Trial and affiliation | Grant explicit shop affiliation where required, accept the current policy and wait for confirmed active coverage. Recheck after a secure session rotation. |
| Lost responses | Run both native targets with `--interrupt`. Require a successful upstream response before each disconnect, one POST each for shop, trial, customer and supplier, one owner membership and applied trial coverage. Verify both parties by directory search. Record whether recovery required a second explicit sign-in. |
| Identity deletion | On the public web page, cancel once and verify no request. Confirm and verify a single accepted request. Run integration tests for owners, staff, unaffiliated accounts and revoked sessions. |

The live runner assumes that the isolated local stack already has a published development trial policy. It accepts
explicit non-default ports only and generates a fresh identity on each run. A live test that fails after a write
can leave fixture data, so inspect the isolated database before tearing it down. App tests also cover refusal to
replay a refresh credential, non-owner access and recovery on later launches without a live upstream.

For the shared-address check, run the merchant rate-limit integration suite with the real PostgreSQL limiter.
The confirmation test distinguishes an eligible user behind a busy address from an invalid proof. An HTTP 429
must carry a positive retry delay, and the blocked request must leave the proof unconsumed. The relaxed local
Docker policy cannot measure carrier false rejection rates.

## Native measurement commands

Use a dedicated test device with no saved session. Keep the benchmark and profile targets separate from merchant
builds. Confirm the device using `adb devices` and select its serial before running Android journeys.

```sh
export ANDROID_SERIAL='replace-with-test-device-serial'
cd src/mobile/android
./gradlew :benchmark:recordLoginProfiles
./gradlew :benchmark:connectedBenchmarkAndroidTest
```

The profile task runs `connectedProfileAndroidTest` and replaces the generated app-specific profiles from
one device. Inspect the diff and repeat the release checks. It records login and typing with names intact. The benchmark variant uses R8.
Keep the generated Baseline and startup rules under version control and verify the compiled profile in the
optimized production artifact. Emulator runs can check the journey and collect rules. Never use them to adjust
performance budgets.

On Apple devices, choose a provisioned device and a signed optimized test build, then run `PerformanceTests`
in the shared scheme. The simulator run in `bun run check:ios` is a smoke test. Launch is measured to first
responsive presentation and the test also requires the identifier field. The typing sample includes XCTest
automation overhead. Measure keystroke-to-render latency separately on the device.

## Hardware and release checks

These are proposed test devices. No simulator measurement qualifies the release for hardware.

| Use | Reference |
|---|---|
| Lower-memory Android, minimum OS | Galaxy A04e running Android 13 |
| Older iPhone, minimum OS | iPhone SE (2nd generation) running iOS 18 |
| Tablets | Galaxy Tab A9 and iPad (A16) |
| Foldable devices | Pixel 10 Pro Fold and iPhone Duo |

Before signing off each milestone, record device model, OS build, refresh rate, app revision and optimization,
window size, locale, theme, text scale, reduced motion, network and warm-up. Repeat compact → expanded → compact
and the reverse with an active keyboard, selected text, an error and a pending request. Exercise cover-screen
resume after suspension, tabletop, book and split view. Check VoiceOver and TalkBack focus and target overlap.
Inspect screen captures for each palette, both modes and widths. Include the longest translated label at maximum
type size. Never retain credentials, real shop details or verification links in captures.

Record raw launch-to-input and typing-to-visible-feedback samples, sample counts and P50, P90 and P95 separately
from network latency. Use optimized device builds. Archive failed runs alongside reruns. The provisional targets in
[the plan](../PLAN.md#performance-budgets-and-evidence) require device calibration. Capture store download estimates
when signing and thinning are available. An unsigned APK and compressed application bundle are build-size indicators.

## Local foundation measurements

The initial empty targets and the first working onboarding build were measured on the same development Mac.
The Android values are unsigned R8 APK bytes. The Apple values are unsigned device arm64 app ZIP bytes.
These measurements exclude store processing and are unsuitable for comparisons between platforms.

| Artifact | Empty shell | Onboarding with v3 receipt artwork |
|---|---:|---:|
| Android production | 270,211 | 3,423,392 |
| iOS release | 23,039 | 1,701,617 |

The Android production build after merging the generated startup and baseline rules had an estimated
download size of 1,882,588 bytes from the SDK analyzer. This estimate is for the tested APK. Obtain a
store-specific result before adopting a size budget.

Before distribution, also verify publishing identifiers, signing assets, account-review operations, public
deletion page, payment rules, privacy disclosures and the store testing tracks. The deferred offline issuance
and recovery work remains a separate release gate.
