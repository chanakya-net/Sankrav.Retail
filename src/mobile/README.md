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

From the repository root, run the following setup once per checkout.

```sh
bun install --frozen-lockfile
bun x playwright install chromium
bun run check:mobile
```

For a working merchant API and web verification links, follow the [signed stack instructions](../../docs/licensing-rollout.md).
Use a development stack with a published local trial policy for activation. Apply merchant migrations before running
the new identity request flow. Email verification and password reset use the web page delivered to the development
mailbox. Open it in the host browser and complete the form, then return to the native app and sign in.

### Android

Set `ANDROID_HOME` and `JAVA_HOME` before running Gradle. Install the platform and build tools declared in
[the app configuration](android/app/build.gradle.kts). Select the development debug variant and an API 33 or newer emulator.

```sh
(cd src/mobile/android && ./gradlew :app:installDevelopmentDebug)
bun run check:android
(cd src/mobile/android && ./gradlew :app:connectedDevelopmentDebugAndroidTest)
python3 scripts/quality/mobile/android/reports.py connected
```

On an Android emulator, the development flavor connects to the host Docker merchant API at `http://10.0.2.2:5277/api/`
with no port forwarding. For a USB-connected device, pass `-Pdevelopment.merchantHost=127.0.0.1` and forward the port
with `adb reverse tcp:5277 tcp:5277` before launching the app. Override the port with `-Pdevelopment.merchantPort=25277`
for a separate development stack. Set `staging.merchantHost` or `production.merchantHost` to the corresponding HTTPS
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

Debug targets the host Docker merchant API at `http://127.0.0.1:5277/api` from the simulator. Override
`MERCHANT_API_URL` for a disposable local API. For distribution set `STAGING_MERCHANT_API_URL` and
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

Use a separate database and ports with the development SMTP capture service, signed merchant and licensing
channels, and an approved test trial policy. Never point these tests at production. They create real test identities,
shops, affiliations, trials, customers and suppliers in the selected local database. The browser case submits a deletion request for a new
shopless account. It never deletes data. The tests use a different random address for each run.

```sh
export INTELIBILL_MERCHANT_API_PORT=25277 INTELIBILL_WEB_PORT=24000 INTELIBILL_MAILPIT_UI_PORT=28025
node src/mobile/verification/live-onboarding.mjs browser
node src/mobile/verification/live-onboarding.mjs android
node src/mobile/verification/live-onboarding.mjs ios
node src/mobile/verification/live-onboarding.mjs android --interrupt
node src/mobile/verification/live-onboarding.mjs ios --interrupt
node src/mobile/verification/live-onboarding.mjs android --gst --interrupt
node src/mobile/verification/live-onboarding.mjs ios --gst --interrupt
```

Each run reads the captured email, finishes enrollment in Chromium, closes a reset link without submitting, opens
it on another browser session, resets the password, and checks that the consumed link and previous password fail.
Android exercises native services in a JVM test. iOS uses XCTest on the simulator. The native tests confirm the
server's trial status after a session restart and sign out. The ordinary platform checks use isolated fixtures.
With `--interrupt`, a test-only loopback server closes the connection after the API accepts each first-shop, trial,
customer and supplier request. The test fails if any command is missing or sent twice, or if the native client cannot recover.
With `--gst` the test creates a synthetic registration for manual entry and verifies the stored GST profile.
It does not send the generated number to a GST lookup provider. An independent sign-in verifies a single shop,
the requested tax regime and an applied trial on each native run.
When a live check fails, inspect the named stage, stack health and local policy setup. Never copy verification
links, passwords or bearer credentials into diagnostics.

## Check failures

- If Android cannot find Java or the platform, check `java -version`, `android sdk list` and the selected Gradle JDK.
  If a dependency changed, review it before updating the relevant Gradle lockfile.
- For a stale Xcode project, regenerate from the pinned XcodeGen release and inspect the resulting project diff.
  Keep derived data separate from source control.
- A pending shop or trial must be reconciled with the API. Clearing secure storage to make a test pass can destroy
  the only durable proof of an unconfirmed operation.
- Run each mandatory check directly. The [combined report](../../scripts/quality/README.md) is optional.
