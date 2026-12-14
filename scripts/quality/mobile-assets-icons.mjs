import assert from 'node:assert/strict';
import { createHash } from 'node:crypto';
import { readFileSync, writeFileSync } from 'node:fs';

// Sankrav Retail brand kit v3. Both platforms supply the install icon's outer shape.
const icons = 'src/frontend/sankrav-retail/public/icons/';
const maskable = readFileSync(icons + 'install-icon-maskable.svg');
const tile = readFileSync(icons + 'icon-512x512.png');
const hash = bytes => createHash('sha256').update(bytes).digest('hex');
const exportsByLayer = {
  app: ['ios', 'Resources/Assets.xcassets/AppIcon.appiconset/AppIcon.png'],
  background: ['android', 'res/drawable-xxxhdpi/launcher_background.png'],
  receipt: ['android', 'res/drawable-xxxhdpi/launcher_receipt.png'],
  monochrome: ['android', 'res/drawable-xxxhdpi/launcher_monochrome.png'],
};

async function render({ source, layer }) {
  const svg = new DOMParser().parseFromString(source, 'image/svg+xml').documentElement;
  const tile = svg.querySelector('rect[fill="url(#retail-tile)"]');
  const paper = svg.querySelector(':scope > path');
  if (!tile || !paper || svg.getAttribute('viewBox') !== '0 0 128 128') throw Error('Unexpected install icon geometry');
  const size = layer === 'app' ? 1024 : 432;
  svg.setAttribute('width', size);
  svg.setAttribute('height', size);
  if (layer !== 'app') {
    // Android clips a 108 dp adaptive layer to its middle 72 dp. Extend only
    // the gradient into the overscan so the visible receipt keeps its proportions.
    svg.setAttribute('viewBox', '-32 -32 192 192');
    if (layer === 'background') {
      svg.replaceChildren(svg.querySelector('defs'), tile);
      for (const axis of ['x', 'y']) tile.setAttribute(axis, '-32');
      for (const edge of ['height', 'width']) tile.setAttribute(edge, '192');
    } else {
      tile.remove();
    }
  }

  const canvas = document.createElement('canvas');
  canvas.width = canvas.height = size;
  const ctx = canvas.getContext('2d');
  async function draw(node) {
    const img = new Image();
    img.src = 'data:image/svg+xml;charset=utf-8,' + encodeURIComponent(new XMLSerializer().serializeToString(node));
    await img.decode();
    ctx.drawImage(img, 0, 0);
  }
  if (layer === 'monochrome') {
    // The themed launcher takes its colour from Android. Cut the glyph and
    // receipt details out of the paper to preserve them in the alpha mask.
    const silhouette = svg.cloneNode(false);
    silhouette.appendChild(paper);
    await draw(silhouette);
    ctx.globalCompositeOperation = 'destination-out';
  }
  await draw(svg);
  if (layer === 'app') {
    document.body.style.margin = '0';
    document.body.replaceChildren(canvas);
  }
  return canvas.toDataURL().split(',')[1];
}

async function rasterize(page, layer) {
  const data = await page.evaluate(render, { source: maskable.toString('utf8'), layer });
  if (layer !== 'app') return Buffer.from(data, 'base64');
  // Apple distribution requires an RGB image without an alpha channel.
  const rgb = await page.locator('canvas').screenshot();
  assert.equal(rgb[25], 2);
  return rgb;
}

export async function writeIcons(page, roots, emit, refresh) {
  emit('android', 'res/drawable-nodpi/brand_symbol.png', tile);
  emit('ios', 'Resources/Assets.xcassets/ReceiptMark.imageset/ReceiptMark.png', tile);
  const stamp = 'src/mobile/brand-digests.json';
  const digests = { 'install-icon-maskable.svg': hash(maskable), 'icon-512x512.png': hash(tile) };
  for (const [layer, [platform, path]] of Object.entries(exportsByLayer)) {
    if (refresh) emit(platform, path, await rasterize(page, layer));
    const bytes = readFileSync(roots[platform] + '/' + path);
    const expected = layer === 'app' ? 1024 : 432;
    assert.equal(bytes.readUInt32BE(16), expected);
    assert.equal(bytes.readUInt32BE(20), expected);
    digests[path] = hash(bytes);
  }
  // Compare bytes on every host without requiring identical SVG anti-aliasing across different operating systems.
  if (refresh) writeFileSync(stamp, JSON.stringify(digests, null, 2) + '\n');
  assert.deepEqual(digests, JSON.parse(readFileSync(stamp, 'utf8')), 'Regenerate brand with --icons');
  emit('android', 'res/mipmap-anydpi/ic_launcher.xml', `<?xml version="1.0" encoding="utf-8"?>
<adaptive-icon xmlns:android="http://schemas.android.com/apk/res/android">
    <background android:drawable="@drawable/launcher_background" />
    <foreground android:drawable="@drawable/launcher_receipt" />
    <monochrome android:drawable="@drawable/launcher_monochrome" />
</adaptive-icon>
`);
  const info = { author: 'xcode', version: 1 };
  const contents = (dir, images) => {
    const data = images ? { images, info } : { info };
    emit('ios', 'Resources/Assets.xcassets/' + dir + 'Contents.json', JSON.stringify(data, null, 2) + '\n');
  };
  contents('');
  contents('ReceiptMark.imageset/', [{ idiom: 'universal', filename: 'ReceiptMark.png', scale: '1x' }]);
  contents('AppIcon.appiconset/', [{ idiom: 'universal', filename: 'AppIcon.png', platform: 'ios', size: '1024x1024' }]);
}
