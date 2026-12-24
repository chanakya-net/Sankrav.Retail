import { mkdirSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

/** Bundles the real web server into `root` beside a minimal browser build, laid out as in the image. */
export async function buildServer(root: string): Promise<string> {
  mkdirSync(join(root, 'browser'));
  writeFileSync(join(root, 'browser/index.html'), '<!doctype html>');
  const bundle = await Bun.build({
    entrypoints: [join(import.meta.dir, '../../src/server.ts')],
    target: 'node',
    outdir: join(root, 'server'),
    naming: 'server.mjs',
  });
  if (!bundle.success) throw new Error('Failed to bundle the web server');
  return bundle.outputs[0].path;
}
