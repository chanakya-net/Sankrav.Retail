import { Injectable } from '@angular/core';
import type { ScopeOwner } from '../../../core/context/shop-scope';
import { isIndexedDbAvailable, openIndexedDb } from '../../../core/storage/indexeddb.util';
import type { TillCapabilities, TillSession } from './till.models';
export interface TillVerification extends ScopeOwner {
  capability: TillCapabilities;
  session: TillSession | null;
  verifiedAt: string;
}
@Injectable({ providedIn: 'root' })
export class TillVerificationStore {
  private writes: Promise<unknown> = Promise.resolve();
  async load(owner: ScopeOwner): Promise<TillVerification | null> {
    await this.writes.catch(() => {});
    return this.transaction(owner, null);
  }
  async save(value: TillVerification): Promise<void> {
    const write = this.writes.catch(() => {}).then(() => this.transaction(value, value));
    this.writes = write;
    await write;
  }
  async invalidate(owner: ScopeOwner): Promise<void> {
    const write = this.writes.catch(() => {}).then(() => this.transaction(owner, null, true));
    this.writes = write;
    await write;
  }
  private async transaction(
    owner: ScopeOwner,
    value: TillVerification | null,
    remove = false,
  ): Promise<TillVerification | null> {
    if (!isIndexedDbAvailable()) throw new Error('Till verification storage unavailable.');
    const db = await openIndexedDb({
      name: 'sankrav-retail-till-verification',
      version: 1,
      blockedMessage: 'Till verification storage blocked.',
      onUpgrade: (database) => {
        if (!database.objectStoreNames.contains('verified')) {
          database.createObjectStore('verified', { keyPath: ['userId', 'shopId'] });
        }
      },
    });
    try {
      return await new Promise((resolve, reject) => {
        const tx = db.transaction('verified', value || remove ? 'readwrite' : 'readonly');
        let result: TillVerification | null = null;
        tx.oncomplete = () => resolve(result);
        tx.onerror = tx.onabort = () =>
          reject(tx.error ?? new Error('Till verification write failed.'));
        const store = tx.objectStore('verified');
        if (remove) {
          store.delete([owner.userId, owner.shopId]);
        } else if (value) {
          store.put(value);
          result = value;
        } else {
          const req = store.get([owner.userId, owner.shopId]);
          req.onsuccess = () => (result = req.result ?? null);
        }
      });
    } finally {
      db.close();
    }
  }
}
