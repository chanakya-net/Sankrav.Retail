import { IDBFactory } from 'fake-indexeddb';

import { KeyValueIndexedDbStore, idbTransaction, openSimpleIndexedDb, withIndexedDb } from './indexeddb.util';

function stubAbortingPutDb(close: ReturnType<typeof vi.fn>) {
  let tx!: {
    oncomplete: (() => void) | null;
    onerror: (() => void) | null;
    onabort: (() => void) | null;
    error: Error | null;
    objectStore: () => { put: () => void };
  };
  vi.stubGlobal('indexedDB', {
    open: () => {
      const req = {
        result: {
          close,
          objectStoreNames: { contains: () => true },
          transaction: () => {
            tx = {
              oncomplete: null,
              onerror: null,
              onabort: null,
              error: new Error('QuotaExceededError'),
              objectStore: () => ({ put: vi.fn() }),
            };
            return tx;
          },
        },
        onsuccess: null as null | (() => void),
        onerror: null as null | (() => void),
        onupgradeneeded: null as null | (() => void),
      };
      queueMicrotask(() => req.onsuccess?.());
      return req;
    },
  });
  return () => tx;
}

describe('indexeddb.util', () => {
  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it('closes database connections in withIndexedDb on both success and failure', async () => {
    const close = vi.fn();
    const fakeDb = { close } as unknown as IDBDatabase;

    const ok = await withIndexedDb(
      async () => fakeDb,
      async () => 'done',
    );
    expect(ok).toBe('done');
    expect(close).toHaveBeenCalledTimes(1);

    await expect(
      withIndexedDb(
        async () => fakeDb,
        async () => {
          throw new Error('boom');
        },
      ),
    ).rejects.toThrow('boom');
    expect(close).toHaveBeenCalledTimes(2);
  });

  it('KeyValueIndexedDbStore reads, writes, and deletes durably using fake-indexeddb', async () => {
    vi.stubGlobal('indexedDB', new IDBFactory());
    const store = new KeyValueIndexedDbStore<{ id: string; value: number }>('test-kv-db', 1, 'items', 'id');

    expect(await store.get('missing')).toBeNull();
    await store.put({ id: 'a', value: 42 });
    expect(await store.get('a')).toEqual({ id: 'a', value: 42 });

    await store.delete('a');
    expect(await store.get('a')).toBeNull();
  });

  it('KeyValueIndexedDbStore.put waits for transaction commit and rejects on abort', async () => {
    const close = vi.fn();
    const getTx = stubAbortingPutDb(close);

    const store = new KeyValueIndexedDbStore<{ id: string }>('abort-db', 1, 'items', 'id');
    const write = store.put({ id: 'a' });
    await Promise.resolve();
    await Promise.resolve();
    getTx().onabort?.();

    await expect(write).rejects.toThrow('QuotaExceededError');
    expect(close).toHaveBeenCalledTimes(1);
  });

  it('attaches onversionchange close handler via openSimpleIndexedDb and resolves idbTransaction on complete', async () => {
    vi.stubGlobal('indexedDB', new IDBFactory());
    const db = await openSimpleIndexedDb('versionchange-db', 1, 'items', 'id');
    expect(typeof db.onversionchange).toBe('function');

    const tx = db.transaction('items', 'readwrite');
    const done = idbTransaction(tx);
    tx.objectStore('items').put({ id: 'k1' });
    await expect(done).resolves.toBeUndefined();
    db.close();
  });
});
