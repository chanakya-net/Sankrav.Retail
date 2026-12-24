#!/usr/bin/env bash
set -euo pipefail

# Choose the earliest installed iOS 18 runtime. Never substitute the current OS.
device="$(python3 -B src/mobile/ios/Configuration/simulator.py minimum --major 18 --name "iPhone 16")"
destination="platform=iOS Simulator,id=$device"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
derived="${IOS_DERIVED_DATA:-$work/DerivedData}"
bundle="${IOS_RESULT_BUNDLE:-$work/Compatibility.xcresult}"
rm -rf "$bundle"
mkdir -p "$(dirname "$bundle")"
build=(-project src/mobile/ios/SankravRetail.xcodeproj -scheme SankravRetail -derivedDataPath "$derived")
# Finish compiling before booting the simulator so build work and cold boot never compete for CPU.
xcodebuild "${build[@]}" -configuration Debug -destination "$destination" build-for-testing
xcrun simctl bootstatus "$device" -b -d
# MerchantIntegrationTests needs a private disposable account and the live local stack.
xcodebuild "${build[@]}" -configuration Debug -destination "$destination" \
  -destination-timeout 120 -parallel-testing-enabled NO -resultBundlePath "$bundle" \
  -skip-testing:SankravRetailTests/MerchantIntegrationTests test-without-building
python3 src/mobile/ios/Configuration/verify-tests.py "$bundle"
