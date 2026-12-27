# Onboarding verification

Use the [mobile commands](../README.md) from the repository root. Run both native checks on the same revision.
Record separate results even when one platform fails. The local stack is only for synthetic data.

## Local service checks

| Exercise | Required observation |
|---|---|
| System-browser sign-in | Complete sign-in in a Custom Tab and a web authentication session. Confirm exact verified return on two Android phones and two iPhones, including process death and duplicate delivery. |
| Return link security | Reject a competing app, wrong host, unsolicited return, canceled browser and expired attempt. Verify that only the initiating installation can spend the return. |
| Owner authority | Resume the same shop draft or switch once after strong proof. Confirm email-needed guidance and retryable paused access. |
| First shop without GST | Create one shop from a new account. Verify the saved tax profile and active membership after a new login. |
| First shop with GST | Use the synthetic manual entry mode. Verify the returned registration, regime and shop. Exercise lookup expiry and permission errors through contract tests. |
| Trial and affiliation | Grant explicit shop affiliation where required, accept the current policy and wait for confirmed active coverage. Recheck after a secure session rotation. |
| Lost responses | Run both native targets with `--interrupt`. Require a successful upstream response before each disconnect, one POST each for shop, trial, customer and supplier, one owner membership and applied trial coverage. Verify both parties by directory search. Record whether recovery required a second explicit sign-in. |
| Identity deletion | Open the central portal from the account menu. Check that no local deletion request is submitted.|

Use a published development trial policy. Inspect the isolated database before teardown after a failed write.

## Native measurement commands

Use a dedicated test device with no saved session. Keep the benchmark and profile targets separate from merchant
builds. Confirm the device using `adb devices` and select its serial before running Android journeys.

```sh
export ANDROID_SERIAL='replace-with-test-device-serial'
cd src/mobile/android
./gradlew :benchmark:recordLoginProfiles
./gradlew :benchmark:connectedBenchmarkAndroidTest
```

Profile recording replaces generated rules. Inspect and commit the diff, repeat release checks and verify the
compiled profile in the optimized production artifact. Never adjust performance budgets from emulator results.

On Apple devices, choose a provisioned device and a signed optimized test build, then run `PerformanceTests`
in the shared scheme. Simulator checks only establish smoke coverage. Measure first responsive presentation
and keystroke-to-render latency on hardware. Separate automation overhead from input latency.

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
