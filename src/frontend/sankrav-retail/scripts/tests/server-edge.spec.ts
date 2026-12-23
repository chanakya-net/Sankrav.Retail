import type { IncomingHttpHeaders } from 'node:http';
import type { Socket } from 'node:net';
import { describe, expect, it } from 'vitest';

import { appleAssociation, createEdgeForwarder } from '../../src/server-edge';

const origin = new URL('https://retail.sankrav.test');

function request(peer: string, host = origin.host) {
  const headers: IncomingHttpHeaders = {
    host, forwarded: 'host=attacker', 'x-forwarded-host': 'attacker', 'x-forwarded-proto': 'http',
    'x-forwarded-for': '203.0.113.5', 'x-forwarded-port': '81',
  };
  return { headers, socket: { remoteAddress: peer } as Socket };
}

describe('TLS edge', () => {
  it.each([
    ['172.30.77.5', '::ffff:172.30.77.5', '172.30.77.4'],
    ['10.12.16.0/22', '10.12.19.254', '10.12.20.0'],
    ['192.168.10.0/24', '::ffff:192.168.10.22', '192.168.11.0'],
    ['fdba:1234::/48', 'fdba:1234::1', 'fdba:1234:1::1'],
  ])('accepts only the public host from %s', (edge, peer, neighbor) => {
    const forward = createEdgeForwarder(origin, edge);
    const req = request(peer);
    expect(forward(req)).toBe(true);
    expect(req.headers).toEqual({
      host: origin.host, 'x-forwarded-for': '203.0.113.5', 'x-forwarded-proto': 'https', 'x-forwarded-host': origin.host,
    });
    expect(forward(request(neighbor))).toBe(false);
    expect(forward(request(peer, 'attacker'))).toBe(false);
    const chain = request(peer);
    chain.headers['x-forwarded-for'] = '192.0.2.1, 192.0.2.2';
    expect(forward(chain)).toBe(true);
    expect(chain.headers['x-forwarded-for']).toBe(peer);
  });

  it.each([undefined, '', '*', '10.0.0.0/0', '192.168.0.0/15', '172.16.0.0/11', '8.8.8.8/24',
    '10.0.0.0/24/1', '10.0.0.0/33', '10.0.0.0/-1', '::/0', 'fc00::/6', 'fd00::/129', '10.2.3.4/foo'])(
    'refuses invalid or unrestricted edge %s at startup', (value) => {
      expect(() => createEdgeForwarder(origin, value)).toThrow();
    },
  );

  it('does not trust any forwarded values in direct development mode', () => {
    const req = request('127.0.0.1');
    expect(createEdgeForwarder(null, undefined)(req)).toBe(true);
    expect(req.headers).toEqual({ host: origin.host, 'x-forwarded-for': '127.0.0.1' });
  });

  it('restricts Universal Links and web credentials to the same signed Retail app', () => {
    const appID = 'ABCDEFGHIJ.com.sankrav.retail.dev';
    expect(appleAssociation(appID)).toEqual({
      applinks: { apps: [], details: [{ appID, paths: ['/app-return/ios'] }] },
      webcredentials: { apps: [appID] },
    });
    expect(appleAssociation('ABCDEFGHIJ.com.sankrav.other')).toBeNull();
  });
});
