# Sankrav Identity SDK

From the repository root, run the bootstrap before the first .NET restore or Docker build, and again after a package update.

```sh
python3 eng/bootstrap-packages.py
python3 eng/bootstrap-packages.py --verify-only
```

Use Python 3.9 or later. The first command prepares the ignored NuGet archives in [identity](identity/).
The second verifies that the local source is complete without connecting to the network.
NuGet maps `Sankrav.Identity.*` to that directory. Other dependencies still need their usual NuGet sources or caches.

Local checkouts and fork PRs download the exact filenames from the public
[Sankrav.Identity release](https://github.com/chanakya-net/Sankrav.Identity/releases) tagged `packages-v<version>`.
Trusted GitHub Actions jobs use the ephemeral job token to fetch the same archives from GitHub Packages.
Never put a token in NuGet.Config, Docker build arguments or image layers.

The script checks every archive against [SHA256SUMS](identity/SHA256SUMS) and the exact family pins in
[Directory.Packages.props](../src/backend/Directory.Packages.props). Once cached, valid archives are reused offline.
Stale SDK versions are removed after successful verification. If a hash fails, check the reviewed manifest and release provenance,
remove the corrupt archive from the local feed, and rerun. Never change a hash just to make a build pass.
If testing locally built archives, use a separate `NUGET_PACKAGES` directory to avoid reusing assemblies under a released version.

## Upgrades

Review the producer's published package attestation for the trusted release workflow on main. Update all family pins and
their release hashes together. Keep the manifest in standard SHA-256 format with two spaces before each filename.
Run `python3 eng/test-bootstrap-packages.py`, bootstrap, then build and test with a clean package cache.
Do not commit package binaries.
