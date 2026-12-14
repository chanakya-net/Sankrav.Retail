"""Fail closed on missing, placeholder or wrong-environment mobile deployment settings."""

import argparse
import os
from pathlib import Path
import plistlib
import re
import subprocess
import zipfile


def require(ok, message):
    if not ok:
        raise SystemExit(message)


def approved_endpoint(environment, configured):
    host = os.environ.get(environment.upper() + "_APPROVED_MERCHANT_HOST", "")
    labels = host.split(".")
    valid = (
        1 < len(labels) and len(host) <= 253
        and re.fullmatch(r"[a-z]{2,63}", labels[-1])
        and labels[-1] not in ("invalid", "test", "example", "local", "localhost")
        and all(re.fullmatch(r"[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?", label) for label in labels)
    )
    require(valid, "Provide the approved HTTPS merchant host for this environment.")
    expected = "https://" + host + "/api"
    require(configured in (expected, expected + "/"), "Merchant URL does not match the approved environment.")


def check_ios(app, identifier, environment):
    with (app / "Info.plist").open("rb") as stream:
        settings = plistlib.load(stream)
    require(settings.get("CFBundleIdentifier") == identifier, "Incorrect Apple distribution identity.")
    approved_endpoint(environment, settings.get("MerchantAPIURL"))
    subprocess.run(["codesign", "--verify", "--strict", "--deep", app], check=True, capture_output=True)
    details = subprocess.run(["codesign", "-dv", "--verbose=4", app], check=True, capture_output=True, text=True)
    team = os.environ.get(environment.upper() + "_SIGNING_TEAM", "")
    require(team and "TeamIdentifier=" + team in details.stderr.splitlines(), "Unexpected signing team.")


def verify_android_signer(report, expected):
    # apksigner uses either numbered signers or signature-scheme prefixes.
    digests = re.findall(r"^.*certificate SHA-256 digest: ([a-fA-F0-9]{64})$", report, flags=re.MULTILINE)
    require(bool(digests) and {value.lower() for value in digests} == {expected.lower()},
            "Unexpected Android signing certificate.")


def check_android(apk, identifier, environment):
    sdk = Path(os.environ["ANDROID_HOME"])
    analyzer = sdk / "cmdline-tools" / os.environ.get("MOBILE_ANDROID_TOOLS", "latest") / "bin" / "apkanalyzer"
    package = subprocess.check_output([analyzer, "manifest", "application-id", apk], text=True, stderr=subprocess.PIPE)
    require(package.strip() == identifier, "Incorrect Android distribution identity.")
    version = re.search(r'buildToolsVersion\s*=\s*"([\d.]+)"',
                        (Path(__file__).resolve().parents[1] / "android/app/build.gradle.kts").read_text())
    require(version, "Missing Android build tools configuration.")
    signer = sdk / "build-tools" / version.group(1) / "apksigner"
    result = subprocess.check_output([signer, "verify", "--print-certs", apk], text=True, stderr=subprocess.PIPE)
    expected = os.environ.get(environment.upper() + "_ANDROID_CERT_SHA256", "").lower()
    verify_android_signer(result, expected)
    with zipfile.ZipFile(apk) as package:
        endpoints = set()
        for name in package.namelist():
            if re.fullmatch(r"classes\d*\.dex", name):
                endpoints.update(re.findall(rb"https://[A-Za-z0-9.-]+/api/\x00", package.read(name)))
        require(len(endpoints) == 1, "Expected exactly one merchant endpoint in the Android package.")
        approved_endpoint(environment, endpoints.pop()[:-1].decode("ascii"))


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("environment", choices=("staging", "production"))
    parser.add_argument("artifact", type=Path, nargs="?")
    args = parser.parse_args()
    identifier = "com.sankrav.retail" + (".staging" if args.environment == "staging" else "")
    if args.artifact is None:
        approved_endpoint(args.environment, os.environ.get("MERCHANT_API_URL"))
    elif args.artifact.suffix == ".app":
        check_ios(args.artifact, identifier, args.environment)
    elif args.artifact.suffix == ".apk":
        check_android(args.artifact, identifier, args.environment)
    else:
        raise SystemExit("Expected a signed .app or .apk.")
    print("Mobile distribution checks passed.")


if __name__ == "__main__":
    try:
        main()
    except (KeyError, OSError, ValueError, plistlib.InvalidFileException, subprocess.CalledProcessError, zipfile.BadZipFile):
        raise SystemExit("Unable to verify the mobile package, signing or build settings.") from None
