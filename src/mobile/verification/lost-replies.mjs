import assert from 'node:assert/strict';
import { createServer, request } from 'node:http';
import { once } from 'node:events';

// Only the native test process connects here. Wait for each upstream commit,
// then close its client connection before any response headers are delivered.
export async function loseCommittedReplies(port, run) {
  const attempts = { shop: 0, trial: 0, customer: 0, supplier: 0 };
  const dropped = new Set();
  let logins = 0;
  const server = createServer((incoming, outgoing) => {
    const path = incoming.url;
    if (!path.startsWith('/api/') || !['GET', 'POST'].includes(incoming.method)) {
      outgoing.writeHead(404).end();
      return;
    }
    if (incoming.method === 'POST' && path === '/api/auth/login') {
      logins++;
      if (logins > 2 || (logins === 2 && (!dropped.has('shop') || dropped.has('trial')))) {
        outgoing.writeHead(409).end();
        return;
      }
    }
    const action = committedAction(incoming.method, path);
    if (action && ++attempts[action] > 1) {
      // Detect the replay without letting the duplicate reach the API.
      outgoing.writeHead(409).end();
      return;
    }
    const upstream = request({
      host: '127.0.0.1', port, path, method: incoming.method,
      headers: { ...incoming.headers, host: 'localhost:' + port, connection: 'close' },
    }, reply => {
      if (action && reply.statusCode >= 200 && reply.statusCode < 300) {
        reply.on('end', () => {
          dropped.add(action);
          outgoing.destroy();
        });
        reply.resume();
        return;
      }
      outgoing.writeHead(reply.statusCode, reply.headers);
      reply.pipe(outgoing);
    });
    upstream.on('error', () => outgoing.destroy());
    incoming.pipe(upstream);
  });
  server.listen(0, '127.0.0.1');
  await once(server, 'listening');
  try {
    await run(server.address().port);
    assert.ok(logins === 1 || logins === 2);
    assert.deepEqual([...dropped], ['shop', 'trial', 'customer', 'supplier']);
    assert.deepEqual(attempts, { shop: 1, trial: 1, customer: 1, supplier: 1 });
    console.log('Recovered lost shop, trial, customer and supplier replies with exactly one POST each.');
  } finally {
    server.close();
    console.log('Native sign-ins', logins, 'reauthentication after shop interruption', logins === 2);
    console.log('Observed submissions', attempts);
  }
}

function committedAction(method, path) {
  if (method !== 'POST') return;
  if (path === '/api/customers') return 'customer';
  if (path === '/api/suppliers') return 'supplier';
  if (path === '/api/shops') return 'shop';
  if (/^\/api\/licensing\/shops\/[a-f0-9-]+\/trial$/i.test(path)) return 'trial';
}
