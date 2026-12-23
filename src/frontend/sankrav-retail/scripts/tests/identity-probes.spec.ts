import { spawn } from 'node:child_process';
import { once } from 'node:events';
import { mkdirSync, mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { createServer, request } from 'node:http';
import { tmpdir } from 'node:os';
import { join } from 'node:path';

import { expect, it } from 'vitest';

const host = 'retail.sankrav.test';

function probe(port: number, path: string) {
  return new Promise<number | undefined>((resolve, reject) => {
    request({ hostname: '127.0.0.1', port, path, method: 'HEAD', headers: { host } }, response => {
      response.resume();
      resolve(response.statusCode);
    }).on('error', reject).end();
  });
}

async function buildServer(root: string): Promise<string> {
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

it('serves Publisher page probes and proxies only the callback to an unassigned API', async () => {
  const root = mkdtempSync(join(tmpdir(), 'retail-probes-'));
  const calls: unknown[] = [];
  const api = createServer((req, res) => {
    calls.push([req.method, req.url, req.headers.host, req.headers['x-forwarded-host'], req.headers['x-forwarded-proto']]);
    res.writeHead(req.method === 'HEAD' && req.url === '/api/identity/callback' ? 204 : 503);
    res.end();
  });
  try {
    const entry = await buildServer(root);
    api.listen(0, '127.0.0.1');
    await once(api, 'listening');
    const address = api.address();
    if (!address || typeof address === 'string') throw new Error('Missing fixture address');
    const child = spawn('node', [entry], {
      env: {
        PATH: process.env['PATH'],
        PORT: '0',
        WEB_BIND_HOST: '127.0.0.1',
        PUBLIC_ORIGIN: 'https://' + host,
        TRUSTED_EDGE: '127.0.0.1',
        API_ORIGIN: 'http://127.0.0.1:' + address.port,
      },
    });
    try {
      const [message] = await once(child.stdout, 'data', { signal: AbortSignal.timeout(5_000) });
      const port = Number(/localhost:(\d+)/.exec(String(message))?.[1]);
      expect(await probe(port, '/join')).toBe(200);
      expect(await probe(port, '/auth/logout-callback')).toBe(200);
      expect(await probe(port, '/api/identity/callback')).toBe(204);
      expect(calls).toEqual([['HEAD', '/api/identity/callback', host, host, 'https']]);
    } finally {
      child.kill();
    }
  } finally {
    api.close();
    rmSync(root, { recursive: true, force: true });
  }
}, 10_000);
