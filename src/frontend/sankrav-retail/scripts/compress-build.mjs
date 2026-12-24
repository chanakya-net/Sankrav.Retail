import { mkdirSync, readFileSync, readdirSync, rmSync, writeFileSync } from 'node:fs';
import { dirname, extname, join, resolve } from 'node:path';
import process from 'node:process';
import { fileURLToPath } from 'node:url';
import { promisify } from 'node:util';
import { brotliCompress, gzip } from 'node:zlib';

/**
 * Writes Brotli and gzip copies of the built text files for `src/server-compression.ts` to serve.
 *
 * Compressing here rather than per request allows the strongest settings and costs the small web
 * container no CPU. The copies sit beside the browser folder, not in it, so the browser folder stays
 * exactly what the service worker manifest describes. Run it last: `finalize-service-worker.mjs`
 * rewrites the worker and its manifests, and a copy made earlier would serve their old content.
 * A file that compression does not shrink gets no copy, so the server sends the original.
 */

const frontendRoot = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const DEFAULT_BUILD_DIR = join(frontendRoot, 'dist', 'INVENTORY');

/** Text formats only: images and fonts in the build are already compressed. */
const COMPRESSIBLE = new Set(['.css', '.html', '.js', '.json', '.svg', '.webmanifest']);

const compressBrotli = promisify(brotliCompress);
const compressGzip = promisify(gzip);

/** Folder name, which is also the Content-Encoding value, and how to fill it. */
const ENCODERS = [
  ['br', (content) => compressBrotli(content)],
  ['gzip', (content) => compressGzip(content, { level: 9 })],
];

export async function compressBuild(buildDir = DEFAULT_BUILD_DIR) {
  const browserDir = join(buildDir, 'browser');
  const compressedDir = join(buildDir, 'compressed');
  const files = readdirSync(browserDir, { recursive: true, withFileTypes: true })
    .filter((entry) => entry.isFile() && COMPRESSIBLE.has(extname(entry.name)))
    .map((entry) => join(entry.parentPath, entry.name).slice(browserDir.length + 1));
  if (files.length === 0) {
    throw new Error(`Nothing to compress in ${browserDir}: build with the production configuration first.`);
  }

  rmSync(compressedDir, { recursive: true, force: true });
  const totals = { files: files.length, original: 0, br: 0, gzip: 0 };
  await Promise.all(files.map(async (file) => {
    const content = readFileSync(join(browserDir, file));
    totals.original += content.length;
    for (const [encoding, encode] of ENCODERS) {
      const compressed = await encode(content);
      if (compressed.length >= content.length) {
        totals[encoding] += content.length;
        continue;
      }
      const target = join(compressedDir, encoding, file);
      mkdirSync(dirname(target), { recursive: true });
      writeFileSync(target, compressed);
      totals[encoding] += compressed.length;
    }
  }));
  return totals;
}

if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const { files, original, br, gzip: gzipped } = await compressBuild();
  const megabytes = (bytes) => (bytes / 1_000_000).toFixed(2);
  console.log(`Compressed ${files} files: ${megabytes(original)} MB, ${megabytes(br)} MB Brotli, ${megabytes(gzipped)} MB gzip.`);
}
