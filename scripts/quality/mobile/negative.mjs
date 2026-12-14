import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { copyFileSync, existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';

function failWith(cwd, command, args, pattern) {
  const result = spawnSync(command, args, { cwd, encoding: 'utf8', maxBuffer: 8 * 1024 * 1024 });
  if (result.error) throw result.error;
  const output = result.stdout + '\n' + result.stderr;
  if (result.signal || !result.status || !pattern.test(output)) {
    throw new Error(command + ' did not reject the invalid example for ' + pattern + '\n' + output.slice(-4000));
  }
}

export function verifySwiftTools(directory) {
  const cwd = 'src/mobile/ios';
  const unsafe = join(directory, 'Unsafe.swift');
  const layout = join(directory, 'Layout.swift');
  const race = join(directory, 'Race.swift');
  const warning = join(directory, 'Warning.swift');
  writeFileSync(unsafe, 'func check() {\n    let _ = try! operation()\n}\n');
  writeFileSync(layout, 'func example(){let value=1}\n');
  writeFileSync(race, '@MainActor final class Cart { var total = 0 }\nfunc edit(_ cart: Cart) { cart.total += 1 }\n');
  writeFileSync(warning, 'func unused() { let amount = 3 }\n');
  const compiler = ['swiftc', '-warnings-as-errors', '-strict-concurrency=complete', '-swift-version', '6', '-typecheck'];
  failWith(cwd, 'swiftlint', ['lint', '--config', '.swiftlint.yml', '--strict', '--reporter', 'json', unsafe], /"force_try"/);
  failWith(cwd, 'xcrun', ['swift-format', 'lint', '--strict', '--configuration', '.swift-format', layout], /error: \[Spacing\]/);
  failWith(cwd, 'xcrun', [...compiler, race], /error: main actor-isolated property 'total'/);
  failWith(cwd, 'xcrun', [...compiler, warning], /error: .*'amount'.*never used/);
}

function writeFixture(path, source) {
  mkdirSync(dirname(path), { recursive: true });
  writeFileSync(path, source);
}

export function verifyAndroidTools(directory) {
  const project = join(directory, 'android');
  const tools = [
    'gradlew', 'gradle/wrapper/gradle-wrapper.jar', 'gradle/wrapper/gradle-wrapper.properties',
    'gradle/libs.versions.toml', 'gradle.properties', 'settings.gradle.kts', 'settings-gradle.lockfile',
    'build.gradle.kts', 'app/build.gradle.kts', 'app/gradle.lockfile', 'detekt.yml', '.editorconfig',
  ];
  if (existsSync('src/mobile/android/benchmark/build.gradle.kts')) {
    tools.push('benchmark/build.gradle.kts', 'benchmark/gradle.lockfile');
  }
  for (const file of tools) {
    mkdirSync(dirname(join(project, file)), { recursive: true });
    copyFileSync('src/mobile/android/' + file, join(project, file));
  }
  const source = project + '/app/src/main';
  writeFixture(source + '/AndroidManifest.xml', '<manifest><application/></manifest>\n');
  writeFixture(source + '/res/layout/example.xml', [
    '<TextView xmlns:android="http://schemas.android.com/apk/res/android"',
    '    android:layout_width="wrap_content" android:layout_height="wrap_content"',
    '    android:text="Untranslated"/>',
  ].join('\n'));
  writeFixture(source + '/java/com/sankrav/retail/Invalid.kt', [
    'package com.sankrav.retail', '', 'import java.time.*', '',
    'fun nextDay(date: LocalDate): LocalDate {',
    '    var result = date',
    ...Array(85).fill('    result = result.plusDays(1)'),
    '    return result', '}', '',
  ].join('\n'));

  failWith(project, './gradlew', [
    '--continue', ':app:ktlint', ':app:detekt', ':app:lintDevelopmentDebug',
  ], /BUILD FAILED/);
  const reports = project + '/app/build/reports/';
  const read = path => readFileSync(reports + path, 'utf8');
  assert.match(read('ktlint.xml'), /no-wildcard-imports/);
  assert.match(read('detekt.xml'), /LongMethod/);
  assert.match(read('lint-results-developmentDebug.xml'), /id="HardcodedText"/);
}
