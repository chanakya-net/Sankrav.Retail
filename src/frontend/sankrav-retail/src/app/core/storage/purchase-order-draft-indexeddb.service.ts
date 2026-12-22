import { Injectable } from '@angular/core';

import type { CreatePurchaseOrderLineRequest } from '../../features/purchase-orders/services/purchase-order.service';
import {
  idbRequest,
  idbTransaction,
  isIndexedDbAvailable,
  openIndexedDb,
  withIndexedDb,
} from './indexeddb.util';

export interface PurchaseOrderDraftRecord {
  readonly userId: string;
  readonly shopId: string;
  readonly purchaseOrderId: string | null;
  readonly supplier: { readonly id: string; readonly name: string } | null;
  readonly orderDate: string | null;
  readonly expectedDeliveryDate: string | null;
  readonly supplierReferenceNumber: string | null;
  readonly notes: string | null;
  readonly lines: readonly CreatePurchaseOrderLineRequest[];
  readonly updatedAt: string;
}

interface StoredPurchaseOrderDraftRecord extends PurchaseOrderDraftRecord {
  readonly draftKey: string;
}

const DATABASE_NAME = 'sankrav-retail-purchase-order-drafts';
/**
 * Schema v2 replaces the unscoped v1 `purchase-order-drafts` store (keyed only by `shopId`) with
 * `scoped-purchase-order-drafts` keyed by `(userId, shopId, purchaseOrderId | 'new')` so users on
 * a shared browser never see each other's drafts and opening an existing PO preserves unsaved new-PO drafts.
 */
const DATABASE_VERSION = 2;
const LEGACY_STORE_NAME = 'purchase-order-drafts';
const STORE_NAME = 'scoped-purchase-order-drafts';

export function purchaseOrderDraftKey(
  userId: string,
  shopId: string,
  purchaseOrderId: string | null = null,
): string {
  return `${userId}::${shopId}::${purchaseOrderId ?? 'new'}`;
}

@Injectable({ providedIn: 'root' })
export class PurchaseOrderDraftIndexedDbService {
  async loadDraft(
    userId: string,
    shopId: string,
    purchaseOrderId: string | null = null,
  ): Promise<PurchaseOrderDraftRecord | null> {
    if (!userId || !shopId || !isIndexedDbAvailable()) {
      return null;
    }
    return withIndexedDb(
      () => this.open(),
      async (db) => {
        const tx = db.transaction(STORE_NAME, 'readonly');
        const stored = (await idbRequest(
          tx.objectStore(STORE_NAME).get(purchaseOrderDraftKey(userId, shopId, purchaseOrderId)),
        )) as StoredPurchaseOrderDraftRecord | undefined;
        if (!stored) {
          return null;
        }
        return {
          userId: stored.userId,
          shopId: stored.shopId,
          purchaseOrderId: stored.purchaseOrderId,
          supplier: stored.supplier,
          orderDate: stored.orderDate,
          expectedDeliveryDate: stored.expectedDeliveryDate,
          supplierReferenceNumber: stored.supplierReferenceNumber,
          notes: stored.notes,
          lines: stored.lines,
          updatedAt: stored.updatedAt,
        };
      },
    );
  }

  async saveDraft(record: PurchaseOrderDraftRecord): Promise<void> {
    if (!record.userId || !record.shopId || !isIndexedDbAvailable()) {
      return;
    }
    const stored: StoredPurchaseOrderDraftRecord = {
      ...record,
      draftKey: purchaseOrderDraftKey(record.userId, record.shopId, record.purchaseOrderId),
      updatedAt: new Date().toISOString(),
    };
    await withIndexedDb(
      () => this.open(),
      async (db) => {
        const tx = db.transaction(STORE_NAME, 'readwrite');
        const committed = idbTransaction(tx);
        tx.objectStore(STORE_NAME).put(stored);
        await committed;
      },
    );
  }

  async clearDraft(
    userId: string,
    shopId: string,
    purchaseOrderId: string | null = null,
  ): Promise<void> {
    if (!userId || !shopId || !isIndexedDbAvailable()) {
      return;
    }
    await withIndexedDb(
      () => this.open(),
      async (db) => {
        const tx = db.transaction(STORE_NAME, 'readwrite');
        const committed = idbTransaction(tx);
        tx.objectStore(STORE_NAME).delete(purchaseOrderDraftKey(userId, shopId, purchaseOrderId));
        await committed;
      },
    );
  }

  private open(): Promise<IDBDatabase> {
    return openIndexedDb({
      name: DATABASE_NAME,
      version: DATABASE_VERSION,
      blockedMessage: 'Purchase order drafts are open in an older tab; reload it to continue.',
      onUpgrade: (database) => {
        if (database.objectStoreNames.contains(LEGACY_STORE_NAME)) {
          // Drop legacy unscoped v1 drafts: they have no userId and cannot be safely attributed.
          database.deleteObjectStore(LEGACY_STORE_NAME);
        }
        if (!database.objectStoreNames.contains(STORE_NAME)) {
          database.createObjectStore(STORE_NAME, { keyPath: 'draftKey' });
        }
      },
    });
  }
}
