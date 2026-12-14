import assert from 'node:assert/strict';
import { execFileSync, spawnSync } from 'node:child_process';
import { mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';
import test from 'node:test';
import { importDiagnostics } from '../mobile-report.mjs';
import { collect } from './analysis.mjs';
import { mergeIssues, swiftLintIssues } from './native-tools.mjs';

const source = 'src/mobile/ios/Configuration/Info.plist';
const finding = { line: 1, column: 2, rule: 'max-depth' };
const output = JSON.stringify({ file: source, issues: [finding] });

function sample() {
  const expected = {
    platform: 'ios', revision: 'release', fingerprint: 'before',
    sources: [source], allowed: new Set([source]),
  };
  const report = {
    platform: expected.platform, revision: expected.revision, fingerprint: expected.fingerprint,
    created: new Date().toISOString(), tools: ['SwiftSyntax'], complete: true,
    files: collect([source], output, 'SwiftSyntax'),
  };
  return { expected, report };
}

test('syntax tools may not omit, duplicate, mislocate or emit invalid rules', () => {
  assert.throws(() => collect([source], '', 'SwiftSyntax'), /Missing analyzer/);
  assert.throws(() => collect([source], output + '\n' + output, 'SwiftSyntax'), /Unexpected analyzer/);
  assert.throws(() => collect([source], output.replace('max-depth', 'unknown'), 'SwiftSyntax'), /Invalid analyzer/);
  assert.throws(() => collect([source], output.replace('"line":1', '"line":0'), 'SwiftSyntax'), /Invalid analyzer/);
  assert.throws(() => collect([source], '{', 'SwiftSyntax'), SyntaxError);
});

test('the audit includes provenance, severity, location, active and suppressed findings', () => {
  const { expected, report } = sample();
  const reason = 'Preserve the transaction boundary';
  report.files[source].push({ ...report.files[source][0], suppressed: true, reason });
  const result = importDiagnostics(report, expected);
  assert.equal(result.status, 'current');
  const [active, suppressed] = result.files[source];
  assert.equal(active.revision, 'release');
  assert.equal(active.platform, 'ios');
  assert.equal(active.tool, 'SwiftSyntax');
  assert.equal(active.severity, 'Error');
  assert.equal(active.line, 1);
  assert.equal(active.column, 2);
  assert.equal(active.suppressed, false);
  assert.equal(suppressed.reason, reason);
  assert.equal(suppressed.suppressed, true);
});

test('missing, stale, invalid and partial reports never count as successful', () => {
  const { expected, report } = sample();
  assert.equal(importDiagnostics(null, expected).status, 'missing');
  for (const state of [{ revision: 'old' }, { fingerprint: 'after' }]) {
    const stale = importDiagnostics({ ...report, ...state }, expected);
    assert.equal(stale.status, 'stale');
    assert.equal(stale.files, undefined);
  }
  assert.equal(importDiagnostics({ ...report, complete: false }, expected).status, 'incomplete');
  assert.equal(importDiagnostics({ ...report, files: {} }, expected).status, 'incomplete');
  assert.equal(importDiagnostics({ ...report, platform: 'android' }, expected).status, 'invalid');
  const issue = report.files[source][0];
  issue.suppressed = true;
  assert.equal(importDiagnostics(report, expected).status, 'invalid');
  issue.reason = 'Reviewed exception';
  issue.line = -1;
  assert.equal(importDiagnostics(report, expected).status, 'invalid');
  assert.equal(importDiagnostics({ ...report, files: { [source]: [], '../untrusted': [] } }, expected).status, 'invalid');
});

test('native adapters require valid signatures and deduplicate repeated findings', () => {
  const files = { [source]: [] };
  const issues = swiftLintIssues([{
    file: resolve(source), rule_id: 'force_try', line: 4, character: 3, reason: 'Avoid forced try',
  }]);
  mergeIssues(files, issues);
  mergeIssues(files, issues);
  assert.equal(files[source].length, 1);
  assert.equal(files[source][0].rule, 'force_try');
  assert.throws(() => mergeIssues(files, [{ file: source }]), /Malformed/);
  assert.throws(() => mergeIssues(files, null), /Incomplete/);
});

test('detekt, ktlint and Android Lint reports reject structural errors instead of producing clean results', t => {
  const directory = mkdtempSync(join(tmpdir(), 'sankrav-report-'));
  t.after(() => rmSync(directory, { recursive: true, force: true }));
  const path = join(directory, 'example.xml');
  const script = 'scripts/quality/mobile/android/reports.py';
  const file = 'src/main/AndroidManifest.xml';
  const row = '<error line="1" column="1" source="detekt.LongMethod" message="Too long"/>';
  writeFileSync(path, '<checkstyle><file name="' + file + '">' + row + '</file></checkstyle>');
  const parse = tool => JSON.parse(execFileSync('python3', [script, 'lint', path, tool], { encoding: 'utf8' }));
  for (const tool of ['ktlint', 'detekt']) {
    assert.equal(parse(tool)[0].file, 'src/mobile/android/app/' + file);
    assert.equal(parse(tool)[0].severity, 'Error');
  }
  writeFileSync(path, '<issues><issue id="HardcodedText" message="Localize"><location file="' + file + '" line="3"/></issue></issues>');
  assert.equal(parse('Android Lint')[0].rule, 'HardcodedText');
  writeFileSync(path, '<truncated/>');
  for (const tool of ['ktlint', 'detekt', 'Android Lint']) {
    assert.notEqual(spawnSync('python3', [script, 'lint', path, tool]).status, 0);
  }
});

test('missing, skipped, failed and partial transition suites fail the Android gate', t => {
  const directory = mkdtempSync(join(tmpdir(), 'sankrav-suite-'));
  t.after(() => rmSync(directory, { recursive: true, force: true }));
  const path = join(directory, 'TEST-Example.xml');
  const code = [
    'import runpy, pathlib, sys',
    'reports = runpy.run_path("scripts/quality/mobile/android/reports.py")',
    'reports["require_tests"](pathlib.Path(sys.argv[1]), {"Transition"})',
  ].join('\n');
  const passes = () => spawnSync('python3', ['-c', code, directory]).status === 0;
  assert.equal(passes(), false);
  for (const invalid of ['<skipped/>', '<error/>', '<failure/>', '']) {
    writeFileSync(path, '<testsuite tests="1"><testcase classname="Transition">' + invalid + '</testcase></testsuite>');
    assert.equal(passes(), !invalid);
  }
  writeFileSync(path, '<testsuite tests="2"><testcase classname="Transition"/></testsuite>');
  assert.equal(passes(), false);
  writeFileSync(path, '<testsuite tests="1"><testcase classname="Unexpected"/></testsuite>');
  assert.equal(passes(), false);
  const child = '<testsuite tests="1"><testcase classname="Transition" name="rotate"/></testsuite>';
  writeFileSync(path, '<testsuites tests="1">' + child + '</testsuites>');
  assert.equal(passes(), true);
  writeFileSync(path, '<testsuites tests="1" failures="1">' + child + '</testsuites>');
  assert.equal(passes(), false);
});

test('older Xcode may omit empty warning arrays but must still report test actions', () => {
  const code = [
    'import json, runpy, sys',
    'reports = runpy.run_path("src/mobile/ios/Configuration/verify-tests.py")',
    'sys.exit(reports["action_warnings"](json.load(sys.stdin)))',
  ].join('\n');
  const passes = actions => spawnSync('python3', ['-c', code], { input: JSON.stringify(actions) }).status === 0;
  const action = issues => ({ actionResult: { issues } });
  assert.equal(passes([action({})]), true);
  assert.equal(passes([action({ warningSummaries: { _values: [] } })]), true);
  assert.equal(passes([]), false);
  assert.equal(passes([{ actionResult: {} }]), false);
  for (const key of ['warningSummaries', 'testWarningSummaries']) {
    assert.equal(passes([action({}), action({ [key]: { _values: [{}] } })]), false);
  }
});
