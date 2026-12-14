#!/usr/bin/env bash
# Hosted Linux runners only. An existing developer AVD must never be replaced.
set -euo pipefail
: "${ANDROID_HOME:?}" "${RUNNER_TEMP:?}"
[[ "${GITHUB_ACTIONS:-}" == true && "$RUNNER_OS" == Linux ]] || exit 1
export ANDROID_AVD_HOME
ANDROID_AVD_HOME="$(mktemp -d "$RUNNER_TEMP/avd.XXXXXX")"
image="system-images;android-${1:?};${2:?};x86_64"
export PATH="$ANDROID_HOME/cmdline-tools/${MOBILE_ANDROID_TOOLS:-latest}/bin:$ANDROID_HOME/emulator:$ANDROID_HOME/platform-tools:$PATH"
sdkmanager --install emulator "$image"
printf 'no\n' | avdmanager create avd --name retail --package "$image" --device pixel_6
if [[ ! -w /dev/kvm ]]; then sudo chown "$(id -u)" /dev/kvm; fi
emulator -avd retail -no-window -no-snapshot -no-boot-anim -no-audio -gpu software -camera-back none &
pid=$!
trap 'kill "$pid" 2>/dev/null || true' EXIT
timeout 180 adb wait-for-device
for _ in {1..120}; do
  kill -0 "$pid"
  if [[ "$(adb shell getprop sys.boot_completed | tr -d '\r')" == 1 ]]; then
    adb shell input keyevent 82
    (cd src/mobile/android && ./gradlew :app:connectedDevelopmentDebugAndroidTest)
    python3 scripts/quality/mobile/android/reports.py connected
    exit 0
  fi
  sleep 2
done
echo 'Android emulator did not finish booting.' >&2
exit 1
