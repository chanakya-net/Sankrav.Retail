#!/usr/bin/env bash
set -euo pipefail

# Choose the earliest installed iOS 18 runtime. Never substitute the current OS.
device="$(xcrun simctl list devices available --json | python3 -c '
import json, sys
devices = json.load(sys.stdin)["devices"]
for runtime, entries in sorted(devices.items()):
    if not runtime.startswith("com.apple.CoreSimulator.SimRuntime.iOS-18-"):
        continue
    for entry in entries:
        if entry["name"] == "iPhone 16" and entry["isAvailable"]:
            print(entry["udid"])
            sys.exit(0)
sys.exit("An available iOS 18 iPhone 16 simulator is required.")
')"
# A hosted runner's first boot takes minutes. Start it now so it overlaps the build.
xcrun simctl boot "$device"
bundle="$(mktemp -d)/Compatibility.xcresult"
# MerchantIntegrationTests needs a private disposable account and the live local stack.
xcodebuild -project src/mobile/ios/SankravRetail.xcodeproj -scheme SankravRetail \
  -configuration Debug -destination "platform=iOS Simulator,id=$device" \
  -parallel-testing-enabled NO -resultBundlePath "$bundle" \
  -skip-testing:SankravRetailTests/MerchantIntegrationTests test
python3 src/mobile/ios/Configuration/verify-tests.py "$bundle"
