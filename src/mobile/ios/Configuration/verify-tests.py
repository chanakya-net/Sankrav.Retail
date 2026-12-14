"""Fail closed on incomplete native suites or runtime warnings in the Xcode result."""

import json
import re
import subprocess
import sys
from pathlib import Path


def cases(nodes):
    for node in nodes:
        if node["nodeType"] == "Test Case":
            if node["result"] != "Passed":
                raise ValueError(f"Test did not pass {node['name']}")
            yield node["nodeIdentifier"]
        yield from cases(node.get("children", []))


def result(section):
    return json.loads(subprocess.check_output(["xcrun", "xcresulttool", "get", "test-results", section, "--path", sys.argv[1]]))


summary = result("summary")
if (
    summary["result"] != "Passed"
    or summary["runtimeWarnings"]
    or summary["skippedTests"]
    or not summary["passedTests"]
    or summary["totalTestCount"] != summary["passedTests"]
):
    raise SystemExit("Tests failed, runtime warnings detected, or incomplete tests")
actual = set(cases(result("tests")["testNodes"]))
expected = set()
for suite in ("SankravRetailTests", "SankravRetailUITests"):
    for source in (Path(__file__).resolve().parents[1] / suite).rglob("*Tests.swift"):
        if source.name == "MerchantIntegrationTests.swift":
            continue
        for test in re.findall(r"\bfunc (test\w+)\(\)", source.read_text()):
            expected.add(f"{source.stem}/{test}()")
if not expected or expected != actual:
    raise SystemExit(f"Missing or unexpected XCTest cases {expected ^ actual}")
print(f"Verified {len(actual)} native tests with no runtime warnings")
