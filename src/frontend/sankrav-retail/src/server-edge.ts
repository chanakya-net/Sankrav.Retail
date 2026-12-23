import type { IncomingMessage } from 'node:http';
import { BlockList, isIP } from 'node:net';

// A configured range may not extend beyond the private network that contains its address.
function privatePrefix(address: string): number {
  if (address.startsWith('10.')) return 8;
  if (address.startsWith('192.168.')) return 16;
  if (/^172\.(1[6-9]|2[0-9]|3[01])\./.test(address)) return 12;
  if (/^f[cd][0-9a-f]{2}:/i.test(address)) return 7;
  return Infinity;
}

function addTrustedPeer(peers: BlockList, value: string) {
  const [address, prefix, extra] = value.split('/');
  const version = isIP(address);
  if (!version || address.includes('%') || extra !== undefined) throw new Error('Invalid TRUSTED_EDGE address');
  const family = version === 4 ? 'ipv4' : 'ipv6';
  if (prefix === undefined) {
    peers.addAddress(address, family);
  } else {
    const bits = Number(prefix);
    // Azure Container Apps uses shared address space for internal ingress. Never trust the whole range.
    const minimum = /^100\.100\./.test(address) ? 17 : privatePrefix(address);
    if (!/^[1-9]\d{0,2}$/.test(prefix) || bits > (version === 4 ? 32 : 128) || bits < minimum) {
      throw new Error('TRUSTED_EDGE must name a single address or a private subnet');
    }
    peers.addSubnet(address, bits, family);
  }
}

export function createEdgeForwarder(publicUrl: URL | null, edge: string | undefined) {
  if (publicUrl && !edge) throw new Error('PUBLIC_ORIGIN requires TRUSTED_EDGE');
  const peers = new BlockList();
  for (const value of edge?.split(',') ?? []) addTrustedPeer(peers, value.trim());
  return (req: Pick<IncomingMessage, 'headers' | 'socket'>): boolean => {
    const peer = req.socket.remoteAddress;
    const trusted = peer && peers?.check(peer, isIP(peer) === 6 ? 'ipv6' : 'ipv4');
    const forwarded = req.headers['x-forwarded-for'];
    for (const header of Object.keys(req.headers)) {
      if (header.startsWith('x-forwarded-') || header === 'forwarded') delete req.headers[header];
    }
    if (publicUrl) {
      if (!trusted || req.headers.host?.toLowerCase() !== publicUrl.host) return false;
      req.headers['x-forwarded-host'] = publicUrl.host;
      req.headers['x-forwarded-proto'] = 'https';
    }
    // The edge may supply a single client IP. Never use an arbitrary proxy chain for rate limits.
    if (trusted && typeof forwarded === 'string' && isIP(forwarded)) {
      req.headers['x-forwarded-for'] = forwarded;
    } else if (peer) {
      req.headers['x-forwarded-for'] = peer;
    }
    return true;
  };
}

export function appleAssociation(appID: string) {
  if (!/^[A-Z0-9]{10}\.com\.sankrav\.retail(?:\.staging|\.dev)?$/.test(appID)) return null;
  return {
    applinks: { apps: [], details: [{ appID, paths: ['/app-return/ios'] }] },
    webcredentials: { apps: [appID] },
  };
}
