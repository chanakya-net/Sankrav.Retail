import { readFileSync } from 'node:fs';
import assert from 'node:assert/strict';

const load = (path) => JSON.parse(readFileSync(path, 'utf8'));
const languages = ['en-IN', 'bn-IN', 'gu-IN', 'hi-IN', 'kn-IN', 'ml-IN', 'mr-IN', 'ta-IN', 'te-IN'];

function androidXml(rows) {
  const entries = Object.entries(rows).map(([key, text]) => {
    const escaped = text.replaceAll('...', '…').replaceAll('&', '&amp;').replaceAll('<', '&lt;').replaceAll('>', '&gt;')
      .replaceAll("'", "\\'").replaceAll('"', '\\"');
    return `    <string name="${key}">${escaped}</string>`;
  });
  return ['<?xml version="1.0" encoding="utf-8"?>', '<resources>', ...entries, '</resources>', ''].join('\n');
}

export function validateTranslations(rows, expected) {
  assert.deepEqual(Object.keys(rows), Object.keys(expected), 'Missing translation');
  for (const [key, value] of Object.entries(rows)) {
    assert.match(key, /^[a-z][a-z_0-9]*$/);
    assert.ok(typeof value === 'string' && value.trim(), `Empty translation for ${key}`);
    // Do not emit web interpolation or ambiguous native formatter arguments.
    assert.doesNotMatch(value, /\{\{|\}\}|%(?:\d+\$)?[a-z@]/i, `Unsupported placeholder in ${key}`);
  }
}

export function writeStrings(emit) {
  const web = load('src/mobile/web-strings.json');
  const { locales, strings } = load('src/mobile/native-strings.json');
  assert.deepEqual(locales, languages);
  for (const [key, values] of Object.entries(strings)) {
    assert.equal(values.length, locales.length, key);
    assert.ok(!Object.hasOwn(web, key), `Duplicate translation ${key}`);
  }
  let expected;
  const catalog = { sourceLanguage: locales[0], strings: {}, version: '1.0' };
  for (const [index, locale] of locales.entries()) {
    const reference = load(`src/frontend/sankrav-retail/public/assets/i18n/${locale}.json`);
    const rows = { app_name: 'Sankrav Retail' };
    for (const [key, path] of Object.entries(web)) {
      rows[key] = path.split('.').reduce((obj, field) => obj?.[field], reference);
    }
    for (const [key, values] of Object.entries(strings)) {
      rows[key] = values[index];
    }
    expected ??= rows;
    validateTranslations(rows, expected);
    for (const [key, value] of Object.entries(rows)) {
      const entry = catalog.strings[key] ??= { extractionState: 'manual', localizations: {} };
      entry.localizations[locale] = { stringUnit: { state: 'translated', value } };
    }
    const qualifier = index === 0 ? '' : '-' + locale.replace('-', '-r');
    emit('android', `res/values${qualifier}/strings.xml`, androidXml(rows));
  }
  emit('ios', 'Resources/Localizable.xcstrings', JSON.stringify(catalog, null, 2) + '\n');
}
