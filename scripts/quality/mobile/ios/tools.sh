#!/usr/bin/env bash
# Install verified, unprivileged CI tools. Keep XcodeGen's bundled settings beside its binary.
set -euo pipefail

directory="$(mktemp -d "${RUNNER_TEMP:?}/mobile-tools.XXXXXX")"
cd "$directory"

fetch() {
  local path="$1" checksum="$2" archive="${1##*/}"
  curl --fail --silent --show-error --location --retry 3 --output "$archive" "https://github.com/$path"
  printf '%s  %s\n' "$checksum" "$archive" | shasum -a 256 -c -
  unzip -q "$archive"
}

fetch realm/SwiftLint/releases/download/0.65.1/portable_swiftlint.zip c1e429b0599cf1b516f369a2d9ec04eaf0e436f3c12b637df8851fa52ff694d0
fetch yonaskolb/XcodeGen/releases/download/2.49.1/xcodegen.zip 85a9fc411a8d0c1679093b9cd56f6cc4d6b360758eb8a0819cc730e10730f63b
./swiftlint version
./xcodegen/bin/xcodegen --version
printf '%s\n' "$directory" "$directory/xcodegen/bin" >>"${GITHUB_PATH:?}"
