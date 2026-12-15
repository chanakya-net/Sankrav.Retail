import { sha256Hex } from './crypto.util';

describe('crypto.util', () => {
  it('hashes strings and byte arrays into lowercase 64-char SHA-256 hex', async () => {
    const fromString = await sha256Hex('abc');
    const fromBytes = await sha256Hex(new TextEncoder().encode('abc'));

    expect(fromString).toBe('ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad');
    expect(fromBytes).toBe(fromString);
  });
});
