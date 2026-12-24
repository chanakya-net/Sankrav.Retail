"""Resolve iOS simulator UDIDs so scripts can pre-boot simulators before running XCTest."""

import argparse
import json
import re
import subprocess
import sys

IOS_RUNTIME_PATTERN = re.compile(r"^com\.apple\.CoreSimulator\.SimRuntime\.iOS-(\d+(?:-\d+)*)$")


def parse_destination(specifier: str) -> dict[str, str]:
    fields: dict[str, str] = {}
    for part in specifier.split(","):
        if "=" not in part:
            continue
        key, value = part.split("=", 1)
        fields[key.strip()] = value.strip()
    return fields


def runtime_version(runtime: str) -> tuple[int, ...] | None:
    match = IOS_RUNTIME_PATTERN.match(runtime)
    if not match:
        return None
    return tuple(int(piece) for piece in match.group(1).split("-"))


def parse_os_version(text: str) -> tuple[int, ...]:
    parts = text.split(".")
    if not parts or any(not piece.isdigit() for piece in parts):
        raise LookupError(f"Unsupported iOS destination OS specifier: {text}")
    return tuple(int(piece) for piece in parts)


def _available_devices(entries: list[dict]) -> list[dict]:
    available = [entry for entry in entries if entry.get("isAvailable")]
    return sorted(available, key=lambda entry: 0 if entry.get("state") == "Booted" else 1)


def _ios_runtimes(devices_by_runtime: dict[str, list[dict]]) -> list[tuple[tuple[int, ...], str, list[dict]]]:
    runtimes: list[tuple[tuple[int, ...], str, list[dict]]] = []
    for runtime, entries in devices_by_runtime.items():
        version = runtime_version(runtime)
        if version is None:
            continue
        runtimes.append((version, runtime, entries))
    return runtimes


def resolve_destination(devices_by_runtime: dict[str, list[dict]], specifier: str) -> str | None:
    fields = parse_destination(specifier)
    platform = fields.get("platform")
    if platform is not None and platform != "iOS Simulator":
        return None

    runtimes = _ios_runtimes(devices_by_runtime)
    target_id = fields.get("id")
    if target_id:
        expected = target_id.lower()
        for _, _, entries in runtimes:
            for entry in _available_devices(entries):
                if entry.get("udid", "").lower() == expected:
                    return entry["udid"]
        if platform == "iOS Simulator":
            raise LookupError(f"No available iOS Simulator matches id={target_id}.")
        return None

    if platform != "iOS Simulator":
        return None

    name = fields.get("name")
    if not name:
        raise LookupError(f"iOS Simulator destination must specify name or id: {specifier}")

    requested_os = fields.get("OS")
    if not requested_os or requested_os.lower() == "latest":
        candidates = sorted(runtimes, key=lambda item: item[0], reverse=True)
    else:
        target = parse_os_version(requested_os)
        matching = [
            item
            for item in runtimes
            if item[0] == target or (len(item[0]) > len(target) and item[0][: len(target)] == target)
        ]
        # Prefer an exact runtime version match before a newer patch release on the same minor.
        candidates = sorted(matching, key=lambda item: (item[0] != target, tuple(-part for part in item[0])))

    for _, _, entries in candidates:
        for entry in _available_devices(entries):
            if entry.get("name") == name:
                return entry["udid"]

    raise LookupError(f"No available iOS Simulator matches destination '{specifier}'.")


def resolve_minimum(devices_by_runtime: dict[str, list[dict]], major: int, name: str) -> str:
    # Choose the earliest installed runtime in the requested major release; never substitute a newer OS.
    matching = sorted(
        (item for item in _ios_runtimes(devices_by_runtime) if item[0][0] == major),
        key=lambda item: item[0],
    )
    for _, _, entries in matching:
        for entry in _available_devices(entries):
            if entry.get("name") == name:
                return entry["udid"]
    raise LookupError(f"An available iOS {major} {name} simulator is required.")


def load_available_devices() -> dict[str, list[dict]]:
    output = subprocess.check_output(["xcrun", "simctl", "list", "devices", "available", "--json"])
    return json.loads(output)["devices"]


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description="Resolve available iOS simulator UDIDs.")
    subparsers = parser.add_subparsers(dest="command", required=True)

    resolve_parser = subparsers.add_parser("resolve")
    resolve_parser.add_argument("--destination", required=True)

    minimum_parser = subparsers.add_parser("minimum")
    minimum_parser.add_argument("--major", type=int, required=True)
    minimum_parser.add_argument("--name", required=True)

    args = parser.parse_args(argv)
    devices = load_available_devices()
    try:
        if args.command == "resolve":
            udid = resolve_destination(devices, args.destination)
            if udid:
                print(udid)
            return 0
        print(resolve_minimum(devices, args.major, args.name))
        return 0
    except LookupError as error:
        print(str(error), file=sys.stderr)
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
