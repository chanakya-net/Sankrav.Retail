# Sankrav Identity SDK

From the repository root, run the bootstrap before the first .NET restore or Docker build, and again after a package update.

```sh
python3 eng/bootstrap-packages.py
python3 eng/bootstrap-packages.py --verify-only
```

Use Python 3.9+ and `--verify-only` for a populated offline feed. Other NuGet dependencies need their usual sources or caches. Keep tokens out of NuGet.Config, Docker arguments and image layers.

On a hash failure, compare [SHA256SUMS](identity/SHA256SUMS) with the [producer release](https://github.com/chanakya-net/Sankrav.Identity/releases). Remove only the corrupt archive and rerun bootstrap. Never change a hash to pass a build. Use a separate `NUGET_PACKAGES` directory for locally built archives.

## Upgrades

Review the producer's published package attestation for the trusted release workflow on main. Update all family pins and
their release hashes together. Keep the manifest in standard SHA-256 format with two spaces before each filename.
Run `python3 eng/test-bootstrap-packages.py`, bootstrap, then build and test with a clean package cache.
Do not commit package binaries.
