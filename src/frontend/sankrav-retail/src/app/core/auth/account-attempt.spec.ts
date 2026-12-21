import { IDBFactory, IDBKeyRange } from 'fake-indexeddb';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import { idbRequest } from '../storage/indexeddb.util';
import { discardAttempt, protectAttempt, takeAttempt } from './account-attempt';

const tab = 'retail.account.attempt';
const data = { tabSecret: 'secret-in-this-tab', mode: 'web', ownerKey: 'owner-intent' } as const;

async function storedKeys(): Promise<{ key: CryptoKey; expires: number }[]> {
  const db = await idbRequest(indexedDB.open('retail-account-attempts'));
  try {
    const store = db.transaction('keys').objectStore('keys');
    return await idbRequest(store.getAll());
  } finally {
    db.close();
  }
}

function envelope(): string {
  const raw = sessionStorage.getItem(tab);
  if (!raw) throw new Error('Expected a protected attempt');
  return raw;
}

beforeEach(() => {
  vi.stubGlobal('indexedDB', new IDBFactory());
  vi.stubGlobal('IDBKeyRange', IDBKeyRange);
});

afterEach(() => {
  vi.restoreAllMocks();
  vi.unstubAllGlobals();
  sessionStorage.clear();
});

describe('protected Account attempts', () => {
  it('keeps the key non-exportable, seals all tab state and spends it before returning the secret', async () => {
    await protectAttempt(data);
    const raw = envelope();
    expect(raw).not.toContain(data.tabSecret);
    expect(raw).not.toContain(data.ownerKey);
    const [entry] = await storedKeys();
    expect(entry.key.extractable).toBe(false);
    await expect(crypto.subtle.exportKey('raw', entry.key)).rejects.toThrow();
    expect(await takeAttempt()).toEqual(data);
    expect(await storedKeys()).toHaveLength(0);
    sessionStorage.setItem(tab, raw);
    expect(await takeAttempt()).toBeNull();
  });

  it('a different tab cannot discover an attempt from the key store alone', async () => {
    await protectAttempt(data);
    const raw = envelope();
    sessionStorage.clear();
    expect(await takeAttempt()).toBeNull();
    sessionStorage.setItem(tab, raw);
    expect(await takeAttempt()).toEqual(data);
  });

  it('refuses modified ciphertext and burns the affected key', async () => {
    await protectAttempt(data);
    const original = JSON.parse(envelope()) as { ciphertext: string };
    const first = original.ciphertext[0] === 'A' ? 'B' : 'A';
    sessionStorage.setItem(tab, JSON.stringify({ ...original, ciphertext: first + original.ciphertext.slice(1) }));
    expect(await takeAttempt()).toBeNull();
    expect(await storedKeys()).toHaveLength(0);
  });

  it('rejects expired attempts and sweeps orphaned keys after a tab closes', async () => {
    const now = Date.now();
    const clock = vi.spyOn(Date, 'now').mockReturnValue(now);
    await protectAttempt(data);
    const abandoned = envelope();
    sessionStorage.clear();
    clock.mockReturnValue(now + 300_000);
    await protectAttempt(data);
    expect(envelope()).not.toBe(abandoned);
    expect(await storedKeys()).toHaveLength(1);
    clock.mockReturnValue(now + 600_000);
    expect(await takeAttempt()).toBeNull();
    expect(await storedKeys()).toHaveLength(0);
  });

  it('clears an abandoned attempt on cancellation', async () => {
    await protectAttempt(data);
    await discardAttempt();
    expect(sessionStorage.getItem(tab)).toBeNull();
    expect(await storedKeys()).toHaveLength(0);
  });

  it('deletes the key when saving the tab envelope fails', async () => {
    const current = sessionStorage;
    vi.stubGlobal('sessionStorage', {
      getItem: current.getItem.bind(current),
      setItem: () => {
        throw new Error('blocked');
      },
    });
    await expect(protectAttempt(data)).rejects.toThrow();
    expect(await storedKeys()).toHaveLength(0);
    expect(sessionStorage.getItem(tab)).toBeNull();
  });

  it('never falls back to plaintext if IndexedDB or key storage is unavailable', async () => {
    vi.stubGlobal('indexedDB', undefined);
    await expect(protectAttempt(data)).rejects.toThrow();
    expect(sessionStorage.getItem(tab)).toBeNull();
    sessionStorage.setItem(tab, JSON.stringify(data));
    expect(await takeAttempt()).toBeNull();
    expect(sessionStorage.getItem(tab)).toBeNull();
  });
});
