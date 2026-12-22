import { writeIcons } from './mobile-assets-icons.mjs';
import assert from 'node:assert/strict';
import { createHash } from 'node:crypto';
import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname } from 'node:path';
import { writeStrings } from './mobile-assets-strings.mjs';
import { writeTokens } from './mobile-assets-theme.mjs';
import { webRequire } from './web-packages.mjs';

const { chromium } = webRequire('@playwright/test');

const check = process.argv.includes('--check');
const roots = { android: 'src/mobile/android/app/src/main', ios: 'src/mobile/ios/SankravRetail' };
const read = (path) => readFileSync(path, 'utf8');
const hash = (bytes) => createHash('sha256').update(bytes).digest('hex');
const stale = [];

function emit(platform, path, content) {
  const file = roots[platform] + '/' + path;
  if (existsSync(file) && readFileSync(file).equals(Buffer.from(content))) return;
  if (check) {
    stale.push(file);
    return;
  }
  mkdirSync(dirname(file), { recursive: true });
  writeFileSync(file, content);
}

function verifyFonts() {
  const fonts = [
    ['IBMPlexSans', 'ibm_plex_sans', '3b031aa4216174205bd8471f88a49b91f093169e9e87bd5262242bc5967fe2e3'],
    ['PlusJakartaSans', 'plus_jakarta_sans', '89b3fb38aa0d275d7a731d0d817a4f1622b316b4d7fbdedcf02ee9099ff68bc8'],
  ];
  for (const [ios, android, sha] of fonts) {
    assert.equal(hash(readFileSync(`${roots.ios}/Resources/Fonts/${ios}.ttf`)), sha, ios);
    assert.equal(hash(readFileSync(`${roots.android}/res/font/${android}.ttf`)), sha, android);
  }
  const license = read('src/frontend/shared/ui/fonts/LICENSE');
  emit('android', 'res/raw/font_license.txt', license);
  emit('ios', 'Resources/Fonts/FontLicense.txt', license);
}

writeStrings(emit);
writeGstStates();
verifyFonts();
const browser = await chromium.launch();
try {
  const page = await browser.newPage();
  const css = read('src/frontend/shared/ui/styles/tokens.css');
  const service = read('src/frontend/shared/ui/src/theme/ib-theme.service.ts');
  const palettes = Array.from(service.matchAll(/\{ id: '([\w-]+)', name: '([^']+)' \}/g), ([, id, name]) => ({ id, name }));
  assert.equal(palettes[0]?.id, 'ib-default');
  assert.deepEqual(new Set(palettes.slice(1).map(p => p.id)), new Set(Array.from(css.matchAll(/data-palette='([^']+)'/g), m => m[1])));
  await writeTokens(page, css, palettes, emit);
  await writeIcons(page, roots, emit, !check && process.argv.includes('--icons'));
} finally {
  await browser.close();
}
assert.equal(stale.length, 0, 'Regenerate with bun scripts/quality/mobile-assets.mjs\n' + stale.join('\n'));
console.log('Verified mobile web palettes, typography, licences and all nine native translations.');

// Use the same statutory names the API prints on an invoice, independent of UI language.
function writeGstStates() {
  const source = read('src/backend/sankrav-retail/Sankrav.Retail.Domain/Common/GstStateCodes.cs');
  const states = Array.from(source.matchAll(/new\("(\d\d)", "([^"]+)", (?:true|false)\)/g), ([, code, name]) => ({ code, name }));
  assert.ok(states.length > 0);
  assert.equal(new Set(states.map(s => s.code)).size, states.length);
  assert.equal(states.length, source.match(/new\("/g)?.length, 'Unparsed GST state');
  const notice = '// Generated from GstStateCodes.cs by scripts/quality/mobile-assets.mjs.\n';
  emit('ios', 'Core/GstStates.generated.swift', notice + `enum GstStates {
    static let all: [(code: String, name: String)] = [
${states.map(s => `        ("${s.code}", "${s.name}"),`).join('\n')}
    ]
}
`);
  emit('android', 'java/com/sankrav/retail/core/GstStates.kt', notice + `package com.sankrav.retail.core

internal object GstStates {
    val all =
        mapOf(
${states.map(s => `            "${s.code}" to "${s.name}",`).join('\n')}
        )
}
`);
}
