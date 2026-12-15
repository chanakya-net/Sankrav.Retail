"""Require reviewed license declarations for every artifact shipped by the release APK."""
from concurrent.futures import ThreadPoolExecutor
import os
from pathlib import Path
import re
import subprocess
import xml.etree.ElementTree as ET

CACHE = Path(os.getenv("GRADLE_USER_HOME", Path.home() / ".gradle")) / "caches/modules-2/files-2.1"
APPROVED = {
    "The Apache Software License, Version 2.0", "The Apache License, Version 2.0", "Apache-2.0",
    "Apache 2.0", "Apache License, Version 2.0", "AGPL-3.0-only",
}
# CameraX includes libyuv. Keep additional declarations limited to the artifacts
# whose redistribution notices ship in the Android scanner asset.
SCANNER_LICENSES = {
    "androidx.camera:camera-core": {"BSD-3-Clause"},
    "org.checkerframework:checker-qual": {"The MIT License"},
}


def read_pom(group, artifact, version):
    for value in (group, artifact, version):
        if not value or not re.fullmatch(r"[\w-]+(?:\.[\w-]+)*", value):
            raise ValueError("Unpinned Maven coordinate")
    name = f"{artifact}-{version}.pom"
    cached = list((CACHE / group / artifact / version).glob(f"*/{name}"))
    if len(cached) == 1:
        return ET.parse(cached[0]).getroot()
    # Some Gradle metadata records contain only the JAR/AAR. Consult the same
    # public repository, using only the locked coordinates, never a URL in a POM.
    root = "https://dl.google.com/dl/android/maven2" if group.startswith("androidx.") else "https://repo.maven.apache.org/maven2"
    path = f"{root}/{group.replace('.', '/')}/{artifact}/{version}/{name}"
    return ET.fromstring(subprocess.check_output(["curl", "-fsS", "--retry", "3", "--max-time", "20", path]))


def verify(coordinate):
    parts = coordinate.split(":")
    for _ in range(5):
        pom = read_pom(*parts)
        licenses = {node.text for node in pom.findall("{*}licenses/{*}license/{*}name")}
        if licenses:
            if not licenses.issubset(APPROVED | SCANNER_LICENSES.get(coordinate.rsplit(":", 1)[0], set())):
                raise ValueError(f"Review license for {coordinate}: {licenses}")
            return
        parent = pom.find("{*}parent")
        if parent is None:
            break
        parts = [parent.findtext("{*}" + key) for key in ["groupId", "artifactId", "version"]]
    raise ValueError(f"No license for {coordinate}")


if __name__ == "__main__":
    lines = Path("src/mobile/android/app/gradle.lockfile").read_text(encoding="utf-8").splitlines()
    runtime = [row.split("=")[0] for row in lines if "productionReleaseRuntimeClasspath" in row]
    if not runtime:
        raise ValueError("No locked release dependencies")
    with ThreadPoolExecutor(max_workers=4) as pool:
        list(pool.map(verify, runtime))
    print(f"Verified license declarations for {len(runtime)} Android production dependencies.")
