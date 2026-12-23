# Sankrav Retail mobile

Open [android](android) in Android Studio or [SankravRetail.xcodeproj](ios/SankravRetail.xcodeproj) in Xcode.
Both apps talk to the merchant API. The [architecture guide](architecture_doc/architecture.md) explains recovery
and authority rules. [PLAN.md](PLAN.md) contains the full release criteria, including later offline work.
See [verification](verification/README.md) for the recovery tests, baseline sizes and hardware matrix.

## Run locally

Install Android Studio with the SDK and emulator, or full Xcode with an iOS simulator. Android uses JDK 21,
the checked-in Gradle wrapper and [version catalog](android/gradle/libs.versions.toml).
Use the Xcode release in [the toolchain pin](ios/.xcode-version). The generated project and scheme are committed.
After changing [project.yml](ios/project.yml) or adding source files, run `(cd src/mobile/ios && xcodegen generate)`.
SwiftLint and XcodeGen release pins and download checksums live in [the CI installer](../../scripts/quality/mobile/ios/tools.sh).
Swift formatting uses `xcrun swift-format`. Never raise either deployment minimum without explicit approval.

From `src/frontend`, which installs the web workspace, run the following setup once per checkout.

```sh
bun install --frozen-lockfile
bun x playwright install chromium
bun run check:mobile
```

Use the local merchant stack with the Sankrav Account overlay. The device and the system browser need
DNS for the Retail and Account HTTPS origins and trust in the local development CA. Configure the association
files with `ANDROID_PACKAGE`, `ANDROID_CERT_SHA256` and `APPLE_APP_ID` (team ID and bundle ID). Both platforms
verify the association on the standard HTTPS port. Publish the association files and serve debug sign-in and app
returns at the same origin, https://retail.sankrav.test. The device must be able to reach the local HTTPS edge.

### Android

Set `ANDROID_HOME` and `JAVA_HOME` before running Gradle. Install the platform and build tools declared in
[the app configuration](android/app/build.gradle.kts). Select the development debug variant and an API 33 or newer emulator.

```sh
(cd src/mobile/android && ./gradlew :app:installDevelopmentDebug)
bun run check:android
(cd src/mobile/android && ./gradlew :app:connectedDevelopmentDebugAndroidTest)
python3 scripts/quality/mobile/android/reports.py connected
```

Development points at Retail's HTTPS edge. Install the local CA only on a disposable test device.
Set `staging.merchantHost` or `production.merchantHost` to the corresponding HTTPS
DNS name in private Gradle settings before packaging. Unconfigured hosts deliberately cannot connect. Release builds
are unsigned until distribution signing is supplied.

### iOS and iPadOS

Select full Xcode in Settings → Locations, or export `DEVELOPER_DIR=/Applications/Xcode.app/Contents/Developer`.
Use the shared SankravRetail scheme in Debug with a simulator. Check `xcrun simctl list devices available` when
a destination is missing. Add the matching runtime in Xcode Settings → Components. A newer SDK alone cannot prove
the app runs on the minimum OS.

```sh
xcodebuild -project src/mobile/ios/SankravRetail.xcodeproj -scheme SankravRetail \
  -configuration Debug -destination 'generic/platform=iOS Simulator' build
bun run check:ios
```

Debug uses the same Retail HTTPS edge as Android. For the local browser return, sign the app with the team
in `APPLE_APP_ID` and enable **Associated Domains Development** in the test device's Developer settings before
installing it. Debug uses [Apple's developer mode](https://developer.apple.com/videos/play/wwdc2020/10098/?time=1135)
for both associated domains so the device can fetch the association file directly from the private Retail host.

For distribution set `STAGING_MERCHANT_API_URL` and
`PRODUCTION_MERCHANT_API_URL` to the respective HTTPS API roots including `/api`. Supply the environment's signing team
outside Git. Simulator checks do not require a distribution certificate.

## Distribution checks

Unsigned CI builds keep their safe placeholder endpoints. Before archiving an iOS app, building an Android release
bundle or using injected release signing, supply the approved host independently of the configured endpoint.
Use the environment variable `PRODUCTION_APPROVED_MERCHANT_HOST` or `STAGING_APPROVED_MERCHANT_HOST` for Gradle.
For Xcode pass the corresponding build setting. Use a DNS host without a scheme, port or path.
The archive check runs with the Xcode build phase and requires Python 3.

Before uploading a signed APK or exported device app, verify the packaged identity, signature and merchant endpoint.
Set the approved host and the expected signing certificate SHA-256 digest in `PRODUCTION_ANDROID_CERT_SHA256`
(lowercase hex without separators) or Apple team ID in `PRODUCTION_SIGNING_TEAM`. For staging substitute the
`STAGING_` prefix and pass `staging`. Use the signed APK produced from the actual bundle when distributing an AAB.
An unsigned build cannot pass this check. Verify connectivity from the signed app in its intended environment.

```sh
python3 -B src/mobile/verification/test_distribution.py
python3 -B src/mobile/verification/distribution.py production /path/to/signed.apk
python3 -B src/mobile/verification/distribution.py production /path/to/SankravRetail.app
```

## Regenerate assets

Run `bun scripts/quality/mobile-assets.mjs` after editing the web tokens, mapped web strings, mobile-only
translations or statutory GST state list. The source [Retail icons](../frontend/sankrav-retail/public/icons/)
match the Sankrav Retail v3 kit. Both apps display the original rounded receipt tile. The platform supplies
the outer mask on the launcher, so the generator uses the square install SVG and separates the Android layers.
After replacing the kit, run `bun scripts/quality/mobile-assets.mjs --icons` and review the digests and icons. The generator reads CSS through the pinned Playwright browser,
including the cascade and alpha blending. The app resources are checked in so neither native build needs a browser.
Run `bun run check:mobile` to detect stale resources. Never edit generated files directly.

The bundled variable typefaces are the upstream Google Fonts releases of
[Plus Jakarta Sans](https://github.com/google/fonts/tree/main/ofl/plusjakartasans) and
[IBM Plex Sans](https://github.com/google/fonts/tree/main/ofl/ibmplexsans). The generator checks both native copies by
SHA-256 and includes the existing [OFL attribution](../frontend/shared/ui/fonts/LICENSE) in both bundles.

## Live acceptance on a disposable stack

Use a separate local database and a published fixture trial policy. The optional integration runner accepts
a private file with a fresh Retail app session for a disposable shopless account that completed the two-step flow.
Pass the absolute path in `RETAIL_QA_SESSIONS` and the isolated local merchant port in `SANKRAV_RETAIL_MERCHANT_API_PORT`.
The file (mode 0600, outside the checkout) contains the unwrapped Retail response under `session`.
For interruption tests include a second independent Retail session for the same merchant under `recoverySession`.
These checks exercise post-admission onboarding, trial, directories, restart and sign-out. They create real local records.
Never put central credentials or tokens in this file. Destroy the test fixture after the run.

```sh
node src/mobile/verification/live-onboarding.mjs android
node src/mobile/verification/live-onboarding.mjs ios
node src/mobile/verification/live-onboarding.mjs android --interrupt
node src/mobile/verification/live-onboarding.mjs ios --gst --interrupt
```

The interruption proxy drops the first successful reply for shop, trial, customer and supplier creation and
requires exactly one submission of each. The GST option exercises manual entry with a synthetic registration.
Use the device matrix for the actual browser round trip and verified-link interception checks.

## Check failures

- If Android cannot find Java or the platform, check `java -version`, `android sdk list` and the selected Gradle JDK.
  If a dependency changed, review it before updating the relevant Gradle lockfile.
- For a stale Xcode project, regenerate from the pinned XcodeGen release and inspect the resulting project diff.
  Keep derived data separate from source control.
- A pending shop or trial must be reconciled with the API. Clearing secure storage to make a test pass can destroy
  the only durable proof of an unconfirmed operation.
- Run each mandatory check directly. The [combined report](../../scripts/quality/README.md) is optional.
