import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { existsSync, lstatSync, readFileSync } from 'node:fs';

const generated = new Set([
  'src/mobile/android/app/src/main/java/com/sankrav/retail/theme/WebTokens.kt',
  'src/mobile/android/app/src/main/java/com/sankrav/retail/core/GstStates.kt',
  'src/mobile/ios/SankravRetail/Core/GstStates.generated.swift',
  'src/mobile/ios/SankravRetail/Theme/BrandTokens.generated.swift',
]);

const platforms = new Set(['android', 'ios']);

function nativeRoot(platform) {
  if (!platforms.has(platform)) throw new Error('Pass android or ios');
  return 'src/mobile/' + platform;
}

export function candidates(...roots) {
  const names = execFileSync('git', ['ls-files', '-z', '--cached', '--others', '--exclude-standard', '--', ...roots], {
    encoding: 'utf8',
    maxBuffer: 16 * 1024 * 1024,
  });
  return Array.from(new Set(names.split('\0').filter(file => file && existsSync(file)))).sort();
}

export function nativeSources(platform) {
  const suffix = platform === 'android' ? '.kt' : '.swift';
  const files = candidates(nativeRoot(platform)).filter(file => file.endsWith(suffix) && !generated.has(file));
  for (const file of files) {
    if (!lstatSync(file).isFile()) throw new Error('Expected regular source file ' + file);
  }
  return files;
}

export function revision() {
  return execFileSync('git', ['rev-parse', 'HEAD'], { encoding: 'utf8' }).trim();
}

export function fingerprint(platform) {
  // Revision alone cannot distinguish two local edits at the same HEAD.
  const hash = createHash('sha256');
  const roots = [
    nativeRoot(platform), 'scripts/quality/mobile', 'scripts/quality/mobile-report.mjs',
    'scripts/quality/scope.mjs', 'src/backend/tests/contracts',
  ];
  const other = platform === 'ios' ? 'android' : 'ios';
  for (const file of candidates(...roots)) {
    if (file.startsWith('scripts/quality/mobile/' + other + '/')) continue;
    const bytes = readFileSync(file);
    hash.update(file).update('\0').update(String(bytes.length)).update('\0').update(bytes);
  }
  return hash.digest('hex');
}

const runtimes = ['developmentDebugRuntimeClasspath', 'stagingReleaseRuntimeClasspath', 'productionReleaseRuntimeClasspath'];

export function validateLockfile(text, catalog) {
  const found = new Set();
  const roots = new Set();
  const dependencies = new Map();
  for (const line of text.trim().split(/\r?\n/)) {
    if (line.startsWith('#') || line.startsWith('empty=') || !line) continue;
    const [dependency, scopes] = line.split('=');
    if (!/^[\w.-]+:[\w.-]+:[\w.-]+$/.test(dependency) || !scopes || /(?:SNAPSHOT|latest)$/i.test(dependency)) {
      throw new Error('Invalid or unpinned Gradle dependency');
    }
    if (found.has(dependency)) throw new Error('Repeated Gradle dependency ' + dependency);
    found.add(dependency);
    dependencies.set(dependency, new Set(scopes.split(',')));
    for (const scope of scopes.split(',')) roots.add(scope);
  }
  for (const scope of [...runtimes, 'androidLintTool', 'detektTool', 'ktlintTool']) {
    if (!roots.has(scope)) throw new Error('Missing Gradle dependency coverage for ' + scope);
  }
  const versions = new Map(Array.from(catalog.matchAll(/^([\w-]+)\s*=\s*"([^"]+)"/gm), ([, name, version]) => [name, version]));
  const shared = {
    kotlin: 'org.jetbrains.kotlin:kotlin-stdlib',
    serialization: 'org.jetbrains.kotlinx:kotlinx-serialization-json-jvm',
    okhttp: 'com.squareup.okhttp3:okhttp',
    retrofit: 'com.squareup.retrofit2:retrofit',
  };
  for (const [name, group] of Object.entries(shared)) {
    const selected = dependencies.get(group + ':' + versions.get(name));
    for (const runtime of runtimes) {
      if (!selected?.has(runtime)) throw new Error('Stale ' + name + ' lock for ' + runtime);
    }
  }
}

export function checkProduction(file, source) {
  if (file.endsWith('.xml') && !/\/src\/(?:development|debug)\//.test(file)) {
    if (/(?:cleartextTrafficPermitted|usesCleartextTraffic)\s*=\s*['"]true['"]/i.test(source)) {
      throw new Error('Android production cleartext exception in ' + file);
    }
  }
  if (/\.(?:plist|pbxproj|xcconfig|yml)$/.test(file)) {
    if (/NS(?:AllowsArbitraryLoads|ExceptionAllowsInsecureHTTPLoads|AllowsLocalNetworking)/.test(source)) {
      throw new Error('App Transport Security exception in ' + file);
    }
  }
  if (file.endsWith('/app/build.gradle.kts')) {
    for (const enabled of ['isMinifyEnabled', 'isShrinkResources', 'allWarningsAsErrors', 'warningsAsErrors']) {
      if (!new RegExp('^\\s*' + enabled + '\\s*=\\s*true\\s*$', 'm').test(source) ||
          new RegExp('^\\s*' + enabled + '\\s*=\\s*false\\b', 'm').test(source)) {
        throw new Error('Missing required Android setting ' + enabled);
      }
    }
    if (!source.includes('lockAllConfigurations()')) throw new Error('Gradle dependency locking must be enabled');
  }
  if (file.endsWith('/project.pbxproj')) {
    for (const setting of ['SWIFT_TREAT_WARNINGS_AS_ERRORS = YES;', 'SWIFT_STRICT_CONCURRENCY = complete;']) {
      if (!source.includes(setting)) throw new Error('Missing required Xcode setting ' + setting);
    }
    if (/SWIFT_TREAT_WARNINGS_AS_ERRORS = NO|SWIFT_STRICT_CONCURRENCY = (?:minimal|targeted)/.test(source)) {
      throw new Error('Unsafe Xcode compiler override');
    }
  }
}

export function credentialsFound(source) {
  const secret = /(?:api[_-]?key|client[_-]?secret|private[_-]?key|password|accessToken|refreshToken)\s*[:=]\s*["'][^\s"']{12,}["']/i;
  return /-----BEGIN (?:[A-Z]+ )?PRIVATE KEY-----/.test(source) || secret.test(source);
}

export function checkSecrets(file, source) {
  const testing = /\/(?:androidTest|test|testMerchant|testFixtures|[^/]*Tests)\//.test(file);
  if (!testing && credentialsFound(source)) throw new Error('Potential embedded credential in ' + file);
}
