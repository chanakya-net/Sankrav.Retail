import { spawn } from 'node:child_process';
import { once } from 'node:events';
import { mkdirSync, mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { createServer, request, type IncomingHttpHeaders } from 'node:http';
import type { AddressInfo } from 'node:net';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { brotliDecompressSync, gunzipSync } from 'node:zlib';

import { afterAll, beforeAll, expect, it } from 'vitest';

import { compressBuild } from '../compress-build.mjs';
import { buildServer } from './web-server-fixture';

const BROWSER = 'gzip, deflate, br, zstd';
const SHELL = '<!doctype html>';
const SCRIPT = 'console.log("retail");\n'.repeat(200);
const TRANSLATIONS = JSON.stringify({ greeting: 'नमस्ते '.repeat(200) });
const IMAGE = 'not really a png';

interface Answer {
  readonly status: number | undefined;
  readonly headers: IncomingHttpHeaders;
  readonly body: Buffer;
}

interface WebServer {
  get(path: string, headers?: Record<string, string>, method?: string): Promise<Answer>;
  stop(): Promise<void>;
}

function fetchFrom(port: number, path: string, headers: Record<string, string>, method: string): Promise<Answer> {
  return new Promise((resolve, reject) => {
    request({ hostname: '127.0.0.1', port, path, headers, method }, (response) => {
      const chunks: Buffer[] = [];
      response.on('data', (chunk: Buffer) => chunks.push(chunk));
      response.on('end', () => resolve({ headers: response.headers, status: response.statusCode, body: Buffer.concat(chunks) }));
    }).on('error', reject).end();
  });
}

/** Runs the real server on a compressed build where `late.js` has no copy and `half.js` only a gzip one. */
async function startWebServer(): Promise<WebServer> {
  const root = mkdtempSync(join(tmpdir(), 'retail-compression-'));
  const entry = await buildServer(root);
  mkdirSync(join(root, 'browser/assets/i18n'), { recursive: true });
  writeFileSync(join(root, 'browser/main-ABC123.js'), SCRIPT);
  writeFileSync(join(root, 'browser/assets/i18n/hi-IN.json'), TRANSLATIONS);
  writeFileSync(join(root, 'browser/photo.png'), IMAGE);
  writeFileSync(join(root, 'browser/half.js'), SCRIPT);
  await compressBuild(root);
  rmSync(join(root, 'compressed/br/half.js'));
  writeFileSync(join(root, 'browser/late.js'), SCRIPT);

  const api = createServer((_req, res) => res.end(SCRIPT));
  api.listen(0, '127.0.0.1');
  await once(api, 'listening');
  const child = spawn('node', [entry], {
    env: {
      PATH: process.env['PATH'],
      PORT: '0',
      WEB_BIND_HOST: '127.0.0.1',
      API_ORIGIN: `http://127.0.0.1:${(api.address() as AddressInfo).port}`,
    },
  });
  const [message] = await once(child.stdout, 'data', { signal: AbortSignal.timeout(5_000) });
  const port = Number(/localhost:(\d+)/.exec(String(message))?.[1]);

  return {
    get: (path, headers = {}, method = 'GET') => fetchFrom(port, path, headers, method),
    stop: async () => {
      child.kill();
      await once(child, 'exit');
      api.close();
      rmSync(root, { recursive: true, force: true });
    },
  };
}

let web: WebServer;

beforeAll(async () => {
  web = await startWebServer();
}, 20_000);

afterAll(() => web.stop());

it('gives a browser the Brotli copy with the original type and cache policy', async () => {
  const { headers, body } = await web.get('/main-ABC123.js', { 'accept-encoding': BROWSER });

  expect(headers['content-encoding']).toBe('br');
  expect(headers['content-type']).toBe('text/javascript; charset=utf-8');
  expect(headers['cache-control']).toBe('public, max-age=31536000');
  expect(headers.vary).toBe('Accept-Encoding');
  expect(headers['x-content-type-options']).toBe('nosniff');
  expect(brotliDecompressSync(body).toString()).toBe(SCRIPT);
});

it('keeps translations revalidated and answers an unchanged copy with 304', async () => {
  const path = '/assets/i18n/hi-IN.json';
  const first = await web.get(path, { 'accept-encoding': BROWSER });
  const again = await web.get(path, { 'accept-encoding': BROWSER, 'if-none-match': String(first.headers.etag) });

  expect(first.headers['cache-control']).toBe('no-cache');
  expect(brotliDecompressSync(first.body).toString()).toBe(TRANSLATIONS);
  expect(again.status).toBe(304);
  expect(again.headers['cache-control']).toBe('no-cache');
});

it.each([
  ['gzip', 'gzip'],
  ['gzip, br;q=0', 'gzip'],
  ['identity', undefined],
  ['', undefined],
])('answers Accept-Encoding "%s" with encoding %s', async (accepted, expected) => {
  const { headers, body } = await web.get('/main-ABC123.js', accepted ? { 'accept-encoding': accepted } : {});

  expect(headers['content-encoding']).toBe(expected);
  expect(headers.vary).toBe('Accept-Encoding');
  expect((expected ? gunzipSync(body) : body).toString()).toBe(SCRIPT);
});

it('keeps the service worker cache-busting query working', async () => {
  const { headers } = await web.get('/main-ABC123.js?ngsw-cache-bust=0.1', { 'accept-encoding': BROWSER });

  expect(headers['content-encoding']).toBe('br');
});

it.each([['/photo.png', IMAGE], ['/late.js', SCRIPT]])('serves %s as built when it has no copy', async (path, content) => {
  const { status, headers, body } = await web.get(path, { 'accept-encoding': BROWSER });

  expect(status).toBe(200);
  expect(headers['content-encoding']).toBeUndefined();
  expect(body.toString()).toBe(content);
});

it('falls back to the gzip copy when only that one exists', async () => {
  const { headers, body } = await web.get('/half.js', { 'accept-encoding': BROWSER });

  expect(headers['content-encoding']).toBe('gzip');
  expect(gunzipSync(body).toString()).toBe(SCRIPT);
});

it('sends the full answer again when the client switches encoding', async () => {
  const brotli = await web.get('/main-ABC123.js', { 'accept-encoding': 'br' });
  const switched = await web.get('/main-ABC123.js', { 'accept-encoding': 'gzip', 'if-none-match': String(brotli.headers.etag) });

  expect(switched.status).toBe(200);
  expect(gunzipSync(switched.body).toString()).toBe(SCRIPT);
});

it.each(['/main-ABC123.js', '/sales/123/print'])('answers HEAD %s with the headers of GET and no body', async (path) => {
  const full = await web.get(path, { 'accept-encoding': BROWSER });
  const head = await web.get(path, { 'accept-encoding': BROWSER }, 'HEAD');

  expect(head.headers['content-encoding']).toBe('br');
  expect(head.headers['content-length']).toBe(full.headers['content-length']);
  expect(head.body).toHaveLength(0);
});

it('does not label a refused range as compressed', async () => {
  const { status, headers } = await web.get('/main-ABC123.js', { 'accept-encoding': BROWSER, range: 'bytes=999999-' });

  expect(status).toBe(416);
  expect(headers['content-encoding']).toBeUndefined();
});

it('compresses the shell for client-side routes', async () => {
  const compressed = await web.get('/sales/123/print', { 'accept-encoding': BROWSER });
  const plain = await web.get('/sales/123/print');

  expect(compressed.headers['content-encoding']).toBe('br');
  expect(compressed.headers['cache-control']).toBe('no-cache');
  expect(compressed.headers['content-type']).toBe('text/html; charset=utf-8');
  expect(brotliDecompressSync(compressed.body).toString()).toBe(SHELL);
  expect(plain.headers['content-encoding']).toBeUndefined();
  expect(plain.body.toString()).toBe(SHELL);
});

it('leaves API answers uncompressed', async () => {
  const { headers, body } = await web.get('/api/ping', { 'accept-encoding': BROWSER });

  expect(headers['content-encoding']).toBeUndefined();
  expect(body.toString()).toBe(SCRIPT);
});

it('replaces copies left by an earlier build and skips files that would not shrink', async () => {
  const root = mkdtempSync(join(tmpdir(), 'retail-compress-build-'));
  try {
    mkdirSync(join(root, 'browser'));
    mkdirSync(join(root, 'compressed/br'), { recursive: true });
    writeFileSync(join(root, 'browser/main-NEW.js'), SCRIPT);
    writeFileSync(join(root, 'browser/tiny.js'), 'x');
    writeFileSync(join(root, 'compressed/br/main-OLD.js'), 'old');

    const totals = await compressBuild(root);

    expect(await Bun.file(join(root, 'compressed/br/main-OLD.js')).exists()).toBe(false);
    expect(await Bun.file(join(root, 'compressed/br/main-NEW.js')).exists()).toBe(true);
    expect(await Bun.file(join(root, 'compressed/gzip/tiny.js')).exists()).toBe(false);
    expect(totals.files).toBe(2);
    expect(totals.br).toBeLessThan(totals.original);
  } finally {
    rmSync(root, { recursive: true, force: true });
  }
});
