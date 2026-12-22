import assert from 'node:assert/strict';
import { execFileSync, spawnSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { existsSync, readFileSync } from 'node:fs';
import test from 'node:test';
import { candidates, checkProduction, checkSecrets, nativeSources, validateLockfile } from './repository.mjs';

const ios = 'src/mobile/ios';
const android = 'src/mobile/android';
const read = file => readFileSync(file, 'utf8');

function ignored(paths) {
  const result = spawnSync('git', ['-c', 'core.excludesFile=/dev/null', 'check-ignore', '--no-index', '--stdin', '-z'], {
    input: paths.join('\0') + '\0', encoding: 'utf8',
  });
  assert.ok([0, 1].includes(result.status), result.stderr);
  return result.stdout.split('\0').filter(Boolean);
}

test('mobile sources, local packages, schemes, tests and reports survive a clean checkout', () => {
  const sentinels = [
    'scripts/quality/mobile-report.mjs',
    'scripts/quality/mobile/android/InspectKotlin.java',
    'scripts/quality/mobile/ios/InspectSwift.swift',
    ios + '/Packages/Invoice/Sources/Invoice/Journal.swift',
    ios + '/Packages/Invoice/Tests/InvoiceTests/JournalTests.swift',
    ios + '/SankravRetail/Resources/Localizable.xcstrings',
    ios + '/SankravRetail.xcodeproj/xcshareddata/xcschemes/SankravRetail.xcscheme',
    ios + '/SankravRetail.xcodeproj/project.xcworkspace/xcshareddata/swiftpm/Package.resolved',
    ios + '/Configuration/Info.plist',
    android + '/gradle/wrapper/gradle-wrapper.jar',
    android + '/app/gradle.lockfile',
    android + '/app/src/main/java/com/sankrav/retail/log/Logger.kt',
    android + '/app/src/test/kotlin/com/sankrav/retail/bin/SaleTest.kt',
    android + '/app/src/androidTest/java/com/sankrav/retail/log/TraceTest.kt',
    android + '/app/src/release/res/xml/network_security_config.xml',
    android + '/app/src/main/res/values-hi-rIN/strings.xml',
  ];
  assert.deepEqual(ignored([...new Set([...sentinels, ...candidates(ios, android)])]), []);
  const sources = [
    android + '/*/src/**/*.kt', android + '/*/src/**/*.xml', ios + '/SankravRetail*/**/*.swift',
    ios + '/Packages/*/Sources/**/*.swift', ios + '/Packages/*/Tests/**/*.swift', ios + '/SankravRetail/**/*.xcstrings',
  ];
  const hidden = execFileSync('git', ['ls-files', '--others', '--ignored', '--exclude-standard', '-z', '--', ...sources], {
    encoding: 'utf8',
  });
  assert.deepEqual(hidden.split('\0').filter(Boolean), [], 'Ignored native source files are missing from CI');
});

test('signing assets, credentials, private settings and generated outputs stay out of Git', () => {
  const hidden = [
    ...['.env', '.env.local', 'key.properties', 'signing.properties', 'local.properties',
      'release.jks', 'key.keystore', 'google-services.json', '.gradle/8/file', '.kotlin/files',
      'app/build/intermediates/manifest.xml', 'app/release/version.aab'].map(name => android + '/' + name),
    ...['.env', 'Signing.p8', 'Signing.p12', 'Signing.cer', 'team.pem', 'test.mobileprovision', 'Configuration/Local.xcconfig',
      'Private.local.xcconfig', 'GoogleService-Info.plist', 'Packages/Invoice/.build/cache', 'build/module.swift',
      'DerivedData/Foo', 'test.xcresult/Info.plist', 'SankravRetail.xcodeproj/xcuserdata/user'].map(name => ios + '/' + name),
    'artifacts/mobile/android.json',
    'artifacts/mobile/ios.json',
  ];
  assert.deepEqual(ignored(hidden), hidden);
});

test('native sources and both kinds of test remain in the scope of each check', () => {
  const kotlin = nativeSources('android');
  const swift = nativeSources('ios');
  for (const directory of ['main', 'test', 'androidTest']) {
    assert.ok(kotlin.some(file => file.includes('/app/src/' + directory + '/')), directory);
  }
  for (const directory of ['SankravRetail', 'SankravRetailTests', 'SankravRetailUITests']) {
    assert.ok(swift.some(file => file.includes('/' + directory + '/')), directory);
  }
  assert.ok(!kotlin.some(file => /\/(WebTokens|GstStates)\.kt$/.test(file)));
  assert.ok(!swift.some(file => /\/(BrandTokens|GstStates)\.generated\.swift$/.test(file)));
});

test('production configuration, compiler rules and credentials are checked in every source set', () => {
  for (const file of candidates(ios, android)) {
    if (!/\.(?:kt|kts|xml|swift|plist|pbxproj|xcconfig|yml|properties)$/.test(file)) continue;
    const source = read(file);
    checkProduction(file, source);
    checkSecrets(file, source);
  }
});

test('reject dummy secrets, transport downgrades and disabled release optimization', () => {
  assert.throws(() => checkSecrets('Config.kt', 'val clientSecret = "' + 'sample'.repeat(4) + '"'), /credential/);
  assert.throws(() => checkProduction('AndroidManifest.xml', '<application android:usesCleartextTraffic="true"/>'), /cleartext/);
  assert.throws(() => checkProduction('network.xml', '<base-config cleartextTrafficPermitted="true"/>'), /cleartext/);
  assert.throws(() => checkProduction('Info.plist', '<key>NSAllowsArbitraryLoads</key><true/>'), /Transport Security/);
  const build = android + '/app/build.gradle.kts';
  const source = read(build);
  assert.throws(() => checkProduction(build, source.replace('isMinifyEnabled = true', 'isMinifyEnabled = false')), /isMinifyEnabled/);
  assert.throws(() => checkProduction(build, source.replace('isShrinkResources = true', 'isShrinkResources = false')), /isShrinkResources/);
});

test('wrapper, Android lockfiles and Swift package pins are present and verifiable', () => {
  const path = android + '/gradle/wrapper/gradle-wrapper';
  const hash = createHash('sha256').update(readFileSync(path + '.jar')).digest('hex');
  assert.equal(hash, '621008afc4f5d59357fcf06ffa644dd5aade5e091bdc363742710445f73cdaf8');
  assert.match(read(path + '.properties'), /^distributionSha256Sum=[a-f0-9]{64}$/m);
  assert.match(read(path + '.properties'), /^distributionUrl=https\\:\/\/services\.gradle\.org\/distributions\/gradle-[\d.]+-bin\.zip$/m);
  const locked = read(android + '/app/gradle.lockfile');
  const catalog = read(android + '/gradle/libs.versions.toml');
  validateLockfile(locked, catalog);
  for (const id of ['kotlin', 'serialization', 'okhttp', 'retrofit']) {
    const invalid = catalog.replace(new RegExp('^' + id + ' = "', 'm'), id + ' = "0.');
    assert.throws(() => validateLockfile(locked, invalid), /Stale/);
  }
  assert.throws(() => validateLockfile(''), /Missing Gradle/);
  assert.throws(() => validateLockfile('bad.example:library:1.+=implementation'), /unpinned/);
  const project = ios + '/SankravRetail.xcodeproj';
  const lock = project + '/project.xcworkspace/xcshareddata/swiftpm/Package.resolved';
  if (!read(project + '/project.pbxproj').includes('XCRemoteSwiftPackageReference')) return;
  assert.ok(existsSync(lock), 'Commit Package.resolved when adding a dependency');
  const { pins } = JSON.parse(read(lock));
  assert.ok(pins?.length);
  for (const pin of pins) assert.match(pin.state.revision, /^[a-f0-9]{40}$/);
});

function checkMobileEndpoints(file, source) {
  const deployment = /\.(?:azurecontainerapps\.io|azurewebsites\.net)\b/i;
  const hostedApi = /https?:\/\/(?:[\w-]+\.)+[a-z]{2,}(?::\d+)?\/api\b/ig;
  const configuredHost = /\b(?:staging|production)\.merchantHost\s*=\s*["']?[\w-]+\.[\w.-]+/i;
  const urls = source.match(hostedApi) ?? [];
  if (deployment.test(source) || configuredHost.test(source) ||
      urls.some(url => !/\.(?:test|invalid|example)(?::\d+)?\/api$/i.test(url))) {
    throw new Error('Use private build settings for the merchant endpoint in ' + file);
  }
}

test('hosted API addresses stay out of mobile source, build settings and documentation', () => {
  for (const file of candidates('src/mobile', '.github/workflows/mobile.yml', 'src/backend/tests/contracts/mobile-onboarding-v1.json')) {
    const content = readFileSync(file);
    if (!content.includes(0)) checkMobileEndpoints(file, content.toString('utf8'));
  }
});

test('endpoint checks reject deployment hosts without echoing their values', () => {
  const hostname = ['sample', 'example', 'org'].join('.');
  const settings = [
    'MERCHANT_API_URL = "https://' + hostname + '/api"',
    'https://sub-domain.' + hostname + ':8443/api/v1',
    'staging.merchantHost=' + hostname,
    ['sample', 'azurewebsites', 'net'].join('.'),
  ];
  for (const source of settings) {
    assert.throws(() => checkMobileEndpoints('config', source), {
      message: 'Use private build settings for the merchant endpoint in config',
    });
  }
});

test('endpoint checks handle long non-API hosts and allow local and reserved test addresses', () => {
  checkMobileEndpoints('config', 'https://' + '-.'.repeat(10000) + 'org/status');
  checkMobileEndpoints('config', 'http://localhost:5000/api http://127.0.0.1/api https://shop.test/api');
});
