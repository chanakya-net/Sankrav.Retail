import type { ServerResponse, IncomingMessage } from 'node:http';
import { Socket } from 'node:net';
import express, { type Response } from 'express';
import { createProxyMiddleware } from 'http-proxy-middleware';
import { readFileSync } from 'node:fs';
import { join, relative } from 'node:path';

import { appleAssociation, createEdgeForwarder } from './server-edge';
import { cacheControlFor } from './server-cache-policy';
import { createShellSender, serveCompressedCopies } from './server-compression';

/**
 * Serves the built single-page application and forwards its API calls.
 *
 * There is no server-side rendering here. Every route in this application is
 * behind an authentication guard whose session lives in browser storage, so a
 * server render could only ever produce the login screen, and the two routes
 * that mattered most had already opted out of it.
 *
 * The process remains because the browser must reach `/api` and `/hubs` on the
 * origin that served the page: that is what removes cross-origin requests, and
 * with them the CORS configuration and the second hostname in the bundle.
 */
const browserDistFolder = join(import.meta.dirname, '../browser');
const compressedDistFolder = join(import.meta.dirname, '../compressed');
/**
 * The shell is read once at startup: it is fixed for the life of a deployment,
 * and answering client-side routes from memory keeps those requests off the
 * file system, so a flood of deep links cannot turn into a flood of disk reads.
 */
const sendShell = createShellSender(readFileSync(join(browserDistFolder, 'index.html')));

const app = express();

/**
 * API_ORIGIN is the API's own origin (scheme, host, port). Without it the proxy
 * is not mounted: `ng serve` talks to the API directly through the absolute URL
 * in the development environment file.
 */
const apiOrigin = process.env['API_ORIGIN'];

const publicUrl = process.env['PUBLIC_ORIGIN'] ? new URL(process.env['PUBLIC_ORIGIN']) : null;
if (publicUrl && (publicUrl.protocol !== 'https:' || publicUrl.href !== publicUrl.origin + '/')) {
  throw new Error('PUBLIC_ORIGIN must be an HTTPS origin');
}
const setForwardedHeaders = createEdgeForwarder(publicUrl, process.env['TRUSTED_EDGE']);

// Signed deliveries must never fall through to browser routes, static files or the normal API.
const receiverOrigin = process.env['RECEIVER_ORIGIN'];
const receiverTarget = process.env['RECEIVER_TARGET'];
if (receiverOrigin || receiverTarget) {
  const receiver = new URL(receiverOrigin ?? '');
  if (!publicUrl || !receiverTarget || receiver.protocol !== 'https:' ||
      receiver.origin !== receiverOrigin || receiver.host === publicUrl.host) {
    throw new Error('A distinct HTTPS receiver and internal destination are required');
  }
  const forwardReceiver = createEdgeForwarder(receiver, process.env['TRUSTED_EDGE']);
  const deliver = createProxyMiddleware({ target: receiverTarget, xfwd: false, on: { error: proxyError } });
  const allowed = new Set(['/internal/identity/events', '/internal/identity/backchannel-logout']);
  app.use((req, res, next) => {
    if (req.headers.host?.toLowerCase() !== receiver.host) return next();
    res.setHeader('Cache-Control', 'no-store');
    if (!allowed.has(req.url) || !['HEAD', 'POST'].includes(req.method) || !forwardReceiver(req)) {
      res.status(404).end();
      return;
    }
    void deliver(req, res, next);
  });
}

// Container probes reach the web process directly and never need API or Account access.
app.get('/health/live', (_req, res) => {
  res.setHeader('Cache-Control', 'no-store');
  res.status(200).end();
});

app.use((req, res, next) => {
  if (!setForwardedHeaders(req)) {
    res.status(400).end();
    return;
  }
  if (/^\/internal(?:\/|$)/i.test(req.path)) {
    res.status(404).end();
    return;
  }
  res.setHeader('Referrer-Policy', 'no-referrer');
  res.setHeader('X-Content-Type-Options', 'nosniff');
  res.setHeader('X-Frame-Options', 'DENY');
  next();
});

// The default proxy failure message includes req.url, which can contain a callback code.
function proxyError(_error: Error, _request: IncomingMessage, response: ServerResponse | Socket): void {
  if ('writeHead' in response && !response.headersSent) {
    response.writeHead(502, { 'Cache-Control': 'no-store', 'Content-Type': 'text/plain' });
    response.end('Service unavailable');
  } else {
    response.destroy();
  }
}

// Preserve the original manual-return document when Chrome ignores an automatic verified-link navigation.
// Manual links and direct visits get the normal fragment-blind fallback.
app.get('/app-return/:channel', (req, res, next) => {
  if (/^[a-z]{1,31}$/.test(req.params.channel) && req.headers.cookie?.split('; ').includes('__Secure-retail-auto=1')) {
    res.clearCookie('__Secure-retail-auto', { path: req.path, secure: true, sameSite: 'strict' });
    res.setHeader('Cache-Control', 'no-store');
    res.status(204).end();
    return;
  }
  next();
});

app.get('/.well-known/assetlinks.json', (_req, res) => {
  const packageName = process.env['ANDROID_PACKAGE'] ?? '';
  const fingerprints = (process.env['ANDROID_CERT_SHA256'] ?? '').split(',').map((v) => v.trim().toUpperCase());
  if (!/^com\.sankrav\.retail(?:\.staging|\.dev)?$/.test(packageName) ||
      !fingerprints.every((fp) => /^(?:[A-F0-9]{2}:){31}[A-F0-9]{2}$/.test(fp))) {
    res.status(404).end();
    return;
  }
  res.json([{
    relation: ['delegate_permission/common.handle_all_urls'],
    target: { namespace: 'android_app', package_name: packageName, sha256_cert_fingerprints: fingerprints },
  }]);
});

app.get('/.well-known/apple-app-site-association', (_req, res) => {
  const association = appleAssociation(process.env['APPLE_APP_ID'] ?? '');
  if (!association) {
    res.status(404).end();
    return;
  }
  res.json(association);
});

const apiProxy = apiOrigin
  ? createProxyMiddleware({
      target: apiOrigin,
      // The Azure HTTPS ingress routes on its own Host. The API restores the verified browser origin.
      changeOrigin: !publicUrl || apiOrigin.startsWith('https://'),
      xfwd: false,
      on: { error: proxyError },
      pathFilter: ['/api/**', '/hubs/**'],
    })
  : null;

if (apiProxy) {
  app.use(apiProxy);
}

/**
 * Hashed build output is immutable and cached for a year. The files whose name
 * never changes are not: index.html names those hashed files, and the service
 * worker files decide which version runs, so a cached copy would keep the
 * previous deployment alive (see server-cache-policy.ts). Compressed copies follow
 * the same rules, and Vary keeps a shared cache from mixing the versions of a file.
 */
function setFileHeaders(res: Response, root: string, path: string): void {
  res.vary('Accept-Encoding');
  const cacheControl = cacheControlFor(relative(root, path));
  if (cacheControl) {
    res.setHeader('Cache-Control', cacheControl);
  }
}

app.use(serveCompressedCopies(compressedDistFolder, setFileHeaders));
app.use(
  express.static(browserDistFolder, {
    maxAge: '1y',
    index: false,
    redirect: false,
    setHeaders: (res: Response, path) => setFileHeaders(res, browserDistFolder, path),
  }),
);

/**
 * Anything left is a client-side route. The application resolves it after the
 * bundle loads, so a deep link such as /sales/123/print has to be answered with
 * the shell rather than a 404.
 */
app.use((req, res) => {
  res.setHeader('Cache-Control', 'no-cache');
  sendShell(req, res);
});

const port = Number(process.env['PORT'] ?? 4000);

const server = app.listen({ port, host: process.env['WEB_BIND_HOST'] }, (error?: Error) => {
  if (error) {
    throw error;
  }

  const address = server.address();
  // eslint-disable-next-line no-console -- Preserve server startup diagnostics.
  console.log(`Web server listening on http://localhost:${typeof address === 'object' && address ? address.port : port}`);
});

if (apiProxy) {
  // Upgrade requests never reach the Express middleware chain, so the proxy has
  // to be attached to the server's own 'upgrade' event.
  server.on('upgrade', (request, socket, head) => {
    if (!(socket instanceof Socket) || !request.url?.startsWith('/hubs/') || !setForwardedHeaders(request)) {
      socket.destroy();
      return;
    }
    apiProxy.upgrade(request, socket, head);
  });
}
