import { test } from 'node:test';
import assert from 'node:assert/strict';
import { checkContrast } from './mobile-assets-theme.mjs';
import { validateTranslations } from './mobile-assets-strings.mjs';

test('missing, blank and interpolated translations fail before native resources are emitted', () => {
  const source = { name: 'Name' };
  validateTranslations({ name: 'नाम' }, source);
  for (const missing of [{}, { name: '' }, { name: ' ' }, { name: '{{ name }}' }, { name: '%1$s' }, { name: '%@' }]) {
    assert.throws(() => validateTranslations(missing, source));
  }
});

test('contrast checks include transparent status backgrounds composited over the native surface', () => {
  const white = [255, 255, 255, 255];
  const black = [0, 0, 0, 255];
  const roles = {
    surface: white, surface2: white, bg: white, ink: black, ink2: black, muted: black, mutedOnSurface2: black,
    primarySoft: [0, 0, 0, 15], primaryInk: black, danger: black, dangerOnSolid: white,
    primary: black, primaryFg: white, successFg: black, successBg: white, dangerFg: black, dangerBg: white,
    warnFg: black, warnBg: white, infoFg: black, infoBg: [0, 0, 0, 10],
  };
  const palette = { id: 'sample', theme: 'light', roles };
  checkContrast(palette);
  roles.infoBg = [0, 0, 0, 230];
  assert.throws(() => checkContrast(palette), /infoFg on infoBg/);
  roles.infoFg = white;
  checkContrast(palette);
  roles.muted = [255, 255, 255, 40];
  assert.throws(() => checkContrast(palette), /muted on surface/);
});
