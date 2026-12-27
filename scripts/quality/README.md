# Frontend checks

Run with the Node runtime supported by the merchant app. The web workspace in `src/frontend` installs the tools.

```sh
(cd src/frontend && bun install --frozen-lockfile && bun run lint)
node --test scripts/quality/*.test.mjs
```

Prefer extracting a cohesive helper. If changing a block would alter behavior, name the specific rule in a local exception and explain the behavior it preserves. Re-run the check after removing or changing the affected code. Unused directives fail the check.

## Native mobile checks

Run from `src/frontend` after the [native toolchain setup](../../src/mobile/README.md).

```sh
bun install --frozen-lockfile
bunx --no-install playwright install chromium
bun run check:mobile
bun run check:android
bun run check:ios
```

Use Node, Python, Bun and Chromium for shared checks. Each platform can be checked independently.

- Refresh both tracked ART profiles with `(cd src/mobile/android && ./gradlew :benchmark:recordLoginProfiles)` on one selected device. With an emulator connected, run `(cd src/mobile/android && ./gradlew :app:connectedDevelopmentDebugAndroidTest)` and then `python3 scripts/quality/mobile/android/reports.py connected` from the repository root.
- Verify folds on real devices. A simulator cannot establish physical hinge behavior.
- For a local parser exception, name the rule and reason immediately above the finding, for example `// mobile-ignore max-lines-per-function -- keep this transaction and rollback together`. Review exceptions in the diff.
- Require **Mobile validation** in branch protection. Investigate skipped selected jobs and missing analyzer output. Review new license families for compatibility with `AGPL-3.0-only` before accepting them.

To reproduce the dependency scan locally, use the Trivy release selected in the mobile workflow.

```sh
scan=$(mktemp -d)
python3 scripts/quality/mobile/android/reports.py collect-locks "$scan/locks"
trivy fs --scanners vuln --severity HIGH,CRITICAL --format json --list-all-pkgs \
  --output "$scan/findings.json" "$scan/locks"
python3 scripts/quality/mobile/android/reports.py vulnerabilities "$scan/findings.json"
```

### Review by hand

Trace session expiry, account and shop changes, pending writes and interrupted rotation. Verify that authorization,
retry policy, local storage and invoice calculations remain outside views, including through indirect dependencies.
Inspect dynamic localization keys, accessibility focus, keyboard and hinge avoidance, large text and contrast on
the actual surfaces. Confirm that no credential, identifier, merchant data or provider error enters diagnostics,
device backups or test artifacts. Review release configuration against [OWASP MASVS](https://mas.owasp.org/MASVS/),
then record device, OS, optimized artifact, input workload, timings and any missing physical coverage.

## Combined maintainability report

Use a Git checkout with the .NET SDK selected by `src/backend/global.json`, Node supported by the merchant app
and Bun selected by `src/frontend/package.json`. From `src/frontend` run

```sh
bun install --frozen-lockfile
bun run audit:quality
```

Run the native checks first or download matching CI diagnostics into `artifacts/mobile/`. Check the revision, generation time and source coverage in `docs/reviews/maintainability.html` before relying on it. Inspect exclusions, including hand edits in migrations paired with a designer file. Missing platform results and failed builds leave gaps. Check the build log and uncompiled files.

Run `bun run lint` separately for browser TypeScript checks. After a successful audit, run `node --test scripts/quality/verify-report.mjs` from the repository root to verify report coverage, locations and duplicate detection.
