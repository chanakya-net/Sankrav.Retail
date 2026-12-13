import { expect, test } from 'bun:test';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';

const frontend = fileURLToPath(new URL('../../../', import.meta.url));
const read = (file: string) => readFileSync(join(frontend, file), 'utf8');
const previousBrand = /intell?i[ -]?bill|provider console|licen[cs](?:e|ing) console/i;
const previousTranslations = /ইন্টেলিবিল|ઇન્ટેલિબિલ|इंटेल[िी]बिल|ಇಂಟೆಲಿಬಿಲ್|ഇന്റലിബില്ല|இன்டெலிபில்ல|ఇంటెలిబిల్/;

test('product names are consistent in translations, templates, titles and install metadata', () => {
  const merchant = 'Sankrav Retail';
  const admin = 'Sankrav Retail Admin';
  for (const [workspace, brand] of [['sankrav-retail', merchant], ['licensing', admin]]) {
    expect(read(`${workspace}/src/index.html`)).toContain(`<title>${brand}</title>`);
    const templates = new Bun.Glob(`${workspace}/src/**/*.html`);
    const assets = new Bun.Glob(`${workspace}/${brand === merchant ? 'public' : 'src'}/assets/i18n/*.json`);
    let locales = 0;
    for (const name of [...templates.scanSync({ cwd: frontend }), ...assets.scanSync({ cwd: frontend })]) {
      const text = read(name);
      expect(text, name).not.toMatch(previousBrand);
      expect(text, name).not.toMatch(previousTranslations);
      if (name.endsWith('.json')) {
        const labels = JSON.parse(text);
        expect(brand === merchant ? labels.shell.appName : labels.console.shell.eyebrow, name).toBe(brand);
        locales++;
      }
    }
    expect(locales).toBeGreaterThan(0);
  }
  const manifest = JSON.parse(read('sankrav-retail/public/manifest.webmanifest'));
  expect(manifest).toMatchObject({ name: merchant, short_name: merchant });
});
