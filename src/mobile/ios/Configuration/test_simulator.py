"""Unit tests for iOS simulator destination resolution."""

import unittest

from simulator import resolve_destination, resolve_minimum


class SimulatorResolutionTest(unittest.TestCase):
    def sample_devices(self) -> dict[str, list[dict]]:
        return {
            "com.apple.CoreSimulator.SimRuntime.watchOS-12-0": [
                {"name": "Apple Watch", "udid": "WATCH-1", "state": "Shutdown", "isAvailable": True},
            ],
            "com.apple.CoreSimulator.SimRuntime.iOS-18-2": [
                {"name": "iPhone 16", "udid": "IOS18-2-SHUTDOWN", "state": "Shutdown", "isAvailable": True},
            ],
            "com.apple.CoreSimulator.SimRuntime.iOS-18-10": [
                {"name": "iPhone 16", "udid": "IOS18-10-BOOTED", "state": "Booted", "isAvailable": True},
            ],
            "com.apple.CoreSimulator.SimRuntime.iOS-27-2": [
                {"name": "iPhone 17", "udid": "IOS27-2-UNAVAIL", "state": "Shutdown", "isAvailable": False},
                {"name": "iPhone 17", "udid": "IOS27-2-SHUTDOWN", "state": "Shutdown", "isAvailable": True},
                {"name": "iPhone 17", "udid": "IOS27-2-BOOTED", "state": "Booted", "isAvailable": True},
            ],
            "com.apple.CoreSimulator.SimRuntime.iOS-27-2-1": [
                {"name": "iPhone 17", "udid": "IOS27-2-1", "state": "Shutdown", "isAvailable": True},
            ],
            "com.apple.CoreSimulator.SimRuntime.iOS-27-3": [
                {"name": "iPhone 17", "udid": "IOS27-3", "state": "Shutdown", "isAvailable": True},
            ],
        }

    def test_resolve_destination_prefers_exact_runtime_and_booted_device(self):
        devices = self.sample_devices()
        udid = resolve_destination(devices, "platform=iOS Simulator,name=iPhone 17,OS=27.2")
        self.assertEqual(udid, "IOS27-2-BOOTED")

    def test_resolve_destination_matches_patch_runtime_when_exact_minor_is_absent(self):
        devices = self.sample_devices()
        del devices["com.apple.CoreSimulator.SimRuntime.iOS-27-2"]
        udid = resolve_destination(devices, "platform=iOS Simulator,name=iPhone 17,OS=27.2")
        self.assertEqual(udid, "IOS27-2-1")

    def test_resolve_destination_uses_latest_runtime_when_os_is_omitted_or_latest(self):
        devices = self.sample_devices()
        self.assertEqual(resolve_destination(devices, "platform=iOS Simulator,name=iPhone 17"), "IOS27-3")
        self.assertEqual(resolve_destination(devices, "platform=iOS Simulator,name=iPhone 17,OS=latest"), "IOS27-3")

    def test_resolve_destination_supports_explicit_id_and_non_simulator_passthrough(self):
        devices = self.sample_devices()
        self.assertEqual(resolve_destination(devices, "platform=iOS Simulator,id=ios27-3"), "IOS27-3")
        self.assertIsNone(resolve_destination(devices, "platform=iOS,id=PHYSICAL-DEVICE"))
        self.assertIsNone(resolve_destination(devices, "generic/platform=iOS Simulator"))

    def test_resolve_destination_fails_closed_when_simulator_is_missing(self):
        devices = self.sample_devices()
        with self.assertRaises(LookupError):
            resolve_destination(devices, "platform=iOS Simulator,name=iPhone 17,OS=26.0")
        with self.assertRaises(LookupError):
            resolve_destination(devices, "platform=iOS Simulator,id=MISSING")

    def test_resolve_minimum_chooses_earliest_numeric_runtime_in_major(self):
        devices = self.sample_devices()
        self.assertEqual(resolve_minimum(devices, 18, "iPhone 16"), "IOS18-2-SHUTDOWN")
        with self.assertRaises(LookupError):
            resolve_minimum(devices, 17, "iPhone 16")


if __name__ == "__main__":
    unittest.main()
