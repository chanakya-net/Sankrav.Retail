#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"

[[ "$(xcodebuild -version | head -n 1)" == "Xcode $(cat .xcode-version)" ]] || {
    echo "Set DEVELOPER_DIR to the full release specified in .xcode-version" >&2
    exit 2
}
[[ "$(swiftlint version)" == 0.65.1 && "$(xcodegen --version)" == "Version: 2.49.1" ]] || {
    echo "Install the versions in scripts/quality/mobile/ios/tools.sh" >&2
    exit 2
}

python3 -B ../verification/test_distribution.py
python3 -B Configuration/test_simulator.py

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
project=SankravRetail.xcodeproj
scheme=xcshareddata/xcschemes/SankravRetail.xcscheme
cp "$project/project.pbxproj" "$work/"
cp "$project/$scheme" "$work/"
xcodegen generate
cmp "$project/project.pbxproj" "$work/project.pbxproj" && cmp "$project/$scheme" "$work/SankravRetail.xcscheme" || {
    echo "The shared Xcode project was stale. Review and include the regenerated project." >&2
    exit 1
}

sources=()
while IFS= read -r -d '' file; do
    sources+=("$file")
done < <(find SankravRetail SankravRetailTests SankravRetailUITests -name '*.swift' \
    ! -path 'SankravRetail/Theme/BrandTokens.generated.swift' ! -path 'SankravRetail/Core/GstStates.generated.swift' -print0)
(( ${#sources[@]} > 0 ))
lint=(swiftlint lint --strict --config .swiftlint.yml --no-cache)
if [[ -n "${SWIFTLINT_REPORT:-}" ]]; then
    "${lint[@]}" --reporter json "${sources[@]}" | tee "$SWIFTLINT_REPORT"
else
    "${lint[@]}" "${sources[@]}"
fi
xcrun swift-format lint --strict --configuration .swift-format "${sources[@]}"

derived=${IOS_DERIVED_DATA:-.build}
destination=${IOS_DESTINATION:-platform=iOS Simulator,name=iPhone 17,OS=27.2}
build=(-project "$project" -scheme SankravRetail -derivedDataPath "$derived")
mkdir -p "$derived/Checks"
bundle="$derived/Checks/Onboarding-$(uuidgen).xcresult"
simulator=$(python3 -B Configuration/simulator.py resolve --destination "$destination")
if [[ -n "$simulator" ]]; then
    test_destination="platform=iOS Simulator,id=$simulator"
    # Finish compiling before booting the simulator so build work and cold boot never compete for CPU.
    xcodebuild "${build[@]}" -configuration Debug -destination "$test_destination" build-for-testing
    xcrun simctl bootstatus "$simulator" -b -d
    xcodebuild "${build[@]}" -configuration Debug -destination "$test_destination" \
        -destination-timeout 120 -resultBundlePath "$bundle" \
        -parallel-testing-enabled NO -skip-testing:SankravRetailTests/MerchantIntegrationTests test-without-building
else
    xcodebuild "${build[@]}" -configuration Debug -destination "$destination" -resultBundlePath "$bundle" \
        -parallel-testing-enabled NO -skip-testing:SankravRetailTests/MerchantIntegrationTests test
fi
python3 Configuration/verify-tests.py "$bundle"

for configuration in Staging Release; do
    xcodebuild "${build[@]}" -configuration "$configuration" -destination 'generic/platform=iOS' CODE_SIGNING_ALLOWED=NO build
    app="$derived/Build/Products/$configuration-iphoneos/SankravRetail.app"
    bundle_id=com.sankrav.retail
    if [[ $configuration == Staging ]]; then bundle_id+=.staging; fi
    [[ "$(plutil -extract CFBundleIdentifier raw -o - "$app/Info.plist")" == "$bundle_id" ]] || exit 1
    [[ "$(plutil -extract MinimumOSVersion raw -o - "$app/Info.plist")" == "18.0" ]] || exit 1
    xcrun vtool -show-build "$app/SankravRetail" | grep -Eq 'minos 18\.0$'
    if plutil -extract NSAppTransportSecurity xml1 -o - "$app/Info.plist" >/dev/null 2>&1; then
        echo "App Transport Security overrides are prohibited" >&2
        exit 1
    fi
done
(
    cd "$derived/Build/Products/Release-iphoneos"
    /usr/bin/zip -rqX "$work/arm64.zip" SankravRetail.app
    printf 'Unsigned release arm64 ZIP, excluding store processing and signing, %s bytes\n' "$(stat -f %z "$work/arm64.zip")"
)
