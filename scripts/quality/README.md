# Frontend checks

Run with the Node runtime supported by the merchant app. The web workspace in `src/frontend` installs the tools.

```sh
(cd src/frontend && bun install --frozen-lockfile && bun run lint)
node --test scripts/quality/*.test.mjs
```

The check covers both apps, shared packages and licensing browser fixtures. It reads tracked and non-ignored new files from Git. Dependencies, generated source headers, generated filenames and output directories are excluded. Keep source features such as billing coverage in scope.

ESLint checks TypeScript, inline Angular templates and external templates. Stylelint checks CSS and SCSS. TypeScript checks Playwright specs, their fixtures and the licensing browser harness against the workspace contracts. See [the limits](scope.mjs) for file length, function length, parameter count, nesting and non-URL line length. Angular enforces the production bundle and component style budgets in each application build.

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

`check:mobile` needs Node, Python, Bun and Chromium. It validates the generated assets, translation coverage,
tracked source and ignored secrets, build settings, dependency locks, report adapters and failed-check examples.
The platform commands use the checked-in project configuration. They require neither a personal IDE profile
nor an installation of the other platform's tools.

- Android uses the Kotlin parser included in the Gradle wrapper distribution, ktlint, detekt and Android Lint.
  It checks development, staging and production IDs, unit tests, the optimized APKs' effective SDK,
  compiled network policy, backup exclusions, R8 output and startup methods in the packaged profile.
  Both ART profile sources must be visible to Git. The baseline must cover launch and add input handling.
  The benchmark APKs compile as part of validation. Refresh the checked-in profiles separately using
  `(cd src/mobile/android && ./gradlew :benchmark:recordLoginProfiles)` on one selected device.
  With a test emulator connected, run `(cd src/mobile/android && ./gradlew :app:connectedDevelopmentDebugAndroidTest)`
  followed by `python3 scripts/quality/mobile/android/reports.py connected`. CI runs this on both supported OS boundaries.
- iOS uses the selected Xcode's SwiftSyntax parser, SwiftLint and swift-format. The native `check.sh` owns the
  simulator tests, concurrency checking and optimized build. A separate CI job runs the unit and UI suites on
  an older macOS image that carries iOS 18 simulators. The current Xcode runner builds release artifacts.
  A simulator test cannot verify a physical fold.
- Each parser checks actual function declarations, parameters and nested control flow, including handwritten tests.
  Kotlin data class property lists and Swift synthesized initializers count as data declarations.
  Declarative layout closures do not increase control-flow depth. Generated token and GST tables are excluded by
  exact path and verified separately. The parser fixtures run in a temporary directory with no changes to the app.
  For a local parser exception, the line immediately above the finding must name its rule and explain the reason,
  for example `// mobile-ignore max-lines-per-function -- keep this transaction and rollback together`.
  A stale marker fails. Native tool failures remain independent. Review exceptions in the diff.

The [mobile workflow](../../.github/workflows/mobile.yml) always reports **Mobile validation** on pull requests.
Only selected jobs may run. A skipped selected job, failed detection or missing analyzer output blocks the gate.
Configure that exact status in branch protection separately. The workflow scans new commits with redaction,
reviews dependency changes and checks Trivy coverage against each Gradle module lock. The release license check reads
cached Maven descriptors, falling back to the original public repositories for missing declarations. Review new
license families for compatibility with `AGPL-3.0-only` before updating the accepted declarations.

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

Open `docs/reviews/maintainability.html` locally. The report is self-contained and ignored by Git.
Check the revision and generation time before using an older report. The command rebuilds the full
solution, reads compiler diagnostics and runs the same ESLint and Stylelint checks as `bun run lint`.
Run `bun run lint` separately for the browser TypeScript check. Normal builds and CI continue to
enforce their rules independently of this report.

Each native check writes an ignored `artifacts/mobile/android.json` or `artifacts/mobile/ios.json`.
Run the platform checks before the audit or download their CI diagnostics into that directory.
The audit imports only matching Git revisions and source fingerprints. It shows missing, stale, invalid and
incomplete results separately. Each imported finding identifies the tool, platform, revision, source location,
severity, rule and any suppression reason. A missing platform does not require an SDK install to audit the web or server.

Use **Status** to separate active findings from suppressions reported by Roslyn and ESLint.
Select **Files** or **Rules** to group the results, then choose a row to inspect the source locations.
The audit exits unsuccessfully on a failed build, an active error or a tooling failure. If compilation
fails, results may be partial. Check the build log and the list of uncompiled files in the report.

The audit includes tracked edits and new non-ignored files in the web check and in the solution's
backend and release fixture directories. Generated files and build outputs are excluded. EF migrations
paired with a designer file are excluded even if they contain hand edits. The report lists exclusions.
Diagnostics for the same shared source location are deduplicated across projects.

After a successful audit, run `node --test scripts/quality/verify-report.mjs` to verify coverage,
source locations and duplicate detection. The regular quality tests need no generated report.
