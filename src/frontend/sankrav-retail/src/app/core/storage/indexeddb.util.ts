export interface OpenIndexedDbOptions {
  readonly name: string;
  readonly version: number;
  readonly onUpgrade: (database: IDBDatabase, transaction: IDBTransaction | null) => void;
  readonly blockedMessage?: string;
}

export function isIndexedDbAvailable(): boolean {
  return typeof indexedDB !== 'undefined';
}

export function openIndexedDb(options: OpenIndexedDbOptions): Promise<IDBDatabase> {
  if (!isIndexedDbAvailable()) {
    return Promise.reject(new Error('IndexedDB is unavailable.'));
  }

  return new Promise<IDBDatabase>((resolve, reject) => {
    const request = indexedDB.open(options.name, options.version);
    let blocked = false;

    request.onupgradeneeded = () => {
      options.onUpgrade(request.result, request.transaction);
    };

    if (options.blockedMessage) {
      request.onblocked = () => {
        blocked = true;
        reject(new Error(options.blockedMessage));
      };
    }

    request.onerror = () => reject(request.error);
    request.onsuccess = () => {
      if (blocked) {
        request.result.close();
        return;
      }
      request.result.onversionchange = () => request.result.close();
      resolve(request.result);
    };
  });
}

export function openSimpleIndexedDb(
  name: string,
  version: number,
  storeName: string,
  keyPath: string | string[],
): Promise<IDBDatabase> {
  return openIndexedDb({
    name,
    version,
    onUpgrade: (database) => {
      if (!database.objectStoreNames.contains(storeName)) {
        database.createObjectStore(storeName, { keyPath });
      }
    },
  });
}

export function idbRequest<T>(request: IDBRequest<T>): Promise<T> {
  return new Promise<T>((resolve, reject) => {
    request.onsuccess = () => resolve(request.result);
    request.onerror = () => reject(request.error);
  });
}

export function idbTransaction(transaction: IDBTransaction): Promise<void> {
  return new Promise<void>((resolve, reject) => {
    transaction.oncomplete = () => resolve();
    transaction.onerror = () => reject(transaction.error ?? new Error('IndexedDB transaction failed.'));
    transaction.onabort = () => reject(transaction.error ?? new Error('IndexedDB transaction aborted.'));
  });
}

export async function withIndexedDb<T>(
  open: () => Promise<IDBDatabase>,
  work: (database: IDBDatabase) => Promise<T>,
): Promise<T> {
  const database = await open();
  try {
    return await work(database);
  } finally {
    database.close();
  }
}

export class KeyValueIndexedDbStore<T> {
  constructor(
    private readonly databaseName: string,
    private readonly databaseVersion: number,
    private readonly storeName: string,
    private readonly keyPath: string,
  ) {}

  async get(key: IDBValidKey): Promise<T | null> {
    if (!isIndexedDbAvailable()) {
      return null;
    }
    return withIndexedDb(
      () => openSimpleIndexedDb(this.databaseName, this.databaseVersion, this.storeName, this.keyPath),
      async (db) => {
        const tx = db.transaction(this.storeName, 'readonly');
        const result = await idbRequest(tx.objectStore(this.storeName).get(key));
        return (result as T | undefined) ?? null;
      },
    );
  }

  async put(record: T): Promise<void> {
    if (!isIndexedDbAvailable()) {
      return;
    }
    await withIndexedDb(
      () => openSimpleIndexedDb(this.databaseName, this.databaseVersion, this.storeName, this.keyPath),
      async (db) => {
        const tx = db.transaction(this.storeName, 'readwrite');
        const committed = idbTransaction(tx);
        tx.objectStore(this.storeName).put(record);
        await committed;
      },
    );
  }

  async delete(key: IDBValidKey): Promise<void> {
    if (!isIndexedDbAvailable()) {
      return;
    }
    await withIndexedDb(
      () => openSimpleIndexedDb(this.databaseName, this.databaseVersion, this.storeName, this.keyPath),
      async (db) => {
        const tx = db.transaction(this.storeName, 'readwrite');
        const committed = idbTransaction(tx);
        tx.objectStore(this.storeName).delete(key);
        await committed;
      },
    );
  }
}
