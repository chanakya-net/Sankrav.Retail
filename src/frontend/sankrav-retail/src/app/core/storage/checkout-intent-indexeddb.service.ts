import { Injectable } from '@angular/core';

import type { RecordSaleRequest } from '../../features/sales/services/sale.models';
import { idbRequest, openSimpleIndexedDb, withIndexedDb } from './indexeddb.util';

export type CheckoutIntentStatus = 'prepared' | 'sending' | 'uncertain' | 'confirmed' | 'rejected';

export const UNRESOLVED_CHECKOUT_STATUSES: readonly CheckoutIntentStatus[] = ['prepared', 'sending', 'uncertain'];

/**
 * One cashier checkout, frozen before it leaves the browser. The request (and therefore its
 * idempotency key) never changes after `prepare`, so every retry replays the same operation.
 */
export interface CheckoutIntent {
  readonly schemaVersion: 1;
  readonly intentId: string;
  readonly userId: string;
  readonly shopId: string;
  readonly idempotencyKey: string;
  readonly request: RecordSaleRequest;
  readonly createdAt: string;
  readonly updatedAt: string;
  readonly status: CheckoutIntentStatus;
  /** Owner tab's send lease; another tab may take over a `sending` intent only after it lapses. */
  readonly sendingUntil: string | null;
  readonly saleId: string | null;
  readonly invoiceNumber: string | null;
  readonly rejectionCode: string | null;
}

export type CheckoutIntentUpdate = (current: CheckoutIntent) => CheckoutIntent | null;

/**
 * Durable store for checkout intents. Writes resolve only once the IndexedDB transaction has
 * committed, so callers can rely on "stored" meaning "survives a reload". Updates run as a
 * read-modify-write inside one readwrite transaction, which IndexedDB serializes across tabs,
 * giving compare-and-set semantics.
 */
@Injectable({ providedIn: 'root' })
export class CheckoutIntentIndexedDbService {
  private readonly databaseName = 'sankrav-retail-checkout-intents';
  private readonly databaseVersion = 1;
  private readonly storeName = 'checkout-intents';

  async add(intent: CheckoutIntent): Promise<void> {
    await withIndexedDb(() => this.openDatabase(), (database) =>
      new Promise<void>((resolve, reject) => {
        const transaction = database.transaction(this.storeName, 'readwrite');
        transaction.oncomplete = () => resolve();
        transaction.onerror = () => reject(transaction.error);
        transaction.onabort = () => reject(transaction.error ?? new Error('Checkout intent write aborted.'));
        transaction.objectStore(this.storeName).add(intent);
      }),
    );
  }

  async get(intentId: string): Promise<CheckoutIntent | null> {
    return withIndexedDb(() => this.openDatabase(), async (database) => {
      const result = await idbRequest(
        database.transaction(this.storeName, 'readonly').objectStore(this.storeName).get(intentId),
      );
      return (result as CheckoutIntent | undefined) ?? null;
    });
  }

  async listByScope(userId: string, shopId: string): Promise<readonly CheckoutIntent[]> {
    return withIndexedDb(() => this.openDatabase(), async (database) => {
      const result = await idbRequest(
        database.transaction(this.storeName, 'readonly').objectStore(this.storeName).getAll(),
      );
      const all = (result as CheckoutIntent[] | undefined) ?? [];
      return all.filter((intent) => intent.userId === userId && intent.shopId === shopId);
    });
  }

  /**
   * Applies `update` to the stored intent atomically. Returns the written intent, or null when
   * the intent is missing or `update` declined (returned null) because its precondition failed.
   */
  async update(intentId: string, update: CheckoutIntentUpdate): Promise<CheckoutIntent | null> {
    return withIndexedDb(() => this.openDatabase(), (database) =>
      new Promise<CheckoutIntent | null>((resolve, reject) => {
        const transaction = database.transaction(this.storeName, 'readwrite');
        const store = transaction.objectStore(this.storeName);
        let written: CheckoutIntent | null = null;
        transaction.oncomplete = () => resolve(written);
        transaction.onerror = () => reject(transaction.error);
        transaction.onabort = () => reject(transaction.error ?? new Error('Checkout intent update aborted.'));

        const request = store.get(intentId);
        request.onsuccess = () => {
          const current = request.result as CheckoutIntent | undefined;
          if (!current) {
            return;
          }
          const next = update(current);
          if (!next) {
            return;
          }
          written = next;
          store.put(next);
        };
      }),
    );
  }

  private openDatabase(): Promise<IDBDatabase> {
    return openSimpleIndexedDb(this.databaseName, this.databaseVersion, this.storeName, 'intentId');
  }
}
