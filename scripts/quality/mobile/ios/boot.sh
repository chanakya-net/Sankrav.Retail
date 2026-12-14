#!/usr/bin/env bash
# Start the CI test simulator without waiting for it. xcodebuild waits when the tests need it.
set -euo pipefail

device="$(xcrun simctl list devices available --json | python3 -c '
import json, sys
name, version = sys.argv[1:]
runtime = "com.apple.CoreSimulator.SimRuntime.iOS-" + version.replace(".", "-")
for entry in json.load(sys.stdin)["devices"].get(runtime, []):
    if entry["name"] == name:
        print(entry["udid"])
        sys.exit(0)
sys.exit(f"No available {name} simulator runs iOS {version}.")
' "${1:?}" "${2:?}")"
xcrun simctl boot "$device"
echo "IOS_DESTINATION=platform=iOS Simulator,id=$device" >>"${GITHUB_ENV:?}"
