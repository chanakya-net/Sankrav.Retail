#!/bin/bash
# The file is consumed by the simulator test and never added to the application bundle.
set -euo pipefail
cd "$(dirname "$0")"
credential_file=${1:?Supply an absolute path to a disposable local merchant JSON fixture}
[[ "$credential_file" == /* && -f "$credential_file" && "$(stat -f '%Lp' "$credential_file")" == 600 ]] || {
    echo "Use a private absolute path with 0600 permissions" >&2
    exit 2
}
device=${IOS_SIMULATOR_ID:-$(xcrun simctl list devices available -j | python3 -c '
import json,sys
print(next(d["udid"] for ds in json.load(sys.stdin)["devices"].values() for d in ds if d["name"] == "iPhone 17"))')}
xcrun simctl bootstatus "$device" -b
build=(-project SankravRetail.xcodeproj -scheme SankravRetail -destination "id=$device"
    -parallel-testing-enabled NO -derivedDataPath "${IOS_DERIVED_DATA:-.build}" -configuration Debug)
export TEST_RUNNER_MERCHANT_FIXTURE="$credential_file"
log=$(mktemp)
trap 'rm -f "$log"' EXIT
xcodebuild "${build[@]}" -only-testing:SankravRetailTests/MerchantIntegrationTests test | tee "$log"
grep -q 'testMerchantOnboarding.* passed' "$log"
