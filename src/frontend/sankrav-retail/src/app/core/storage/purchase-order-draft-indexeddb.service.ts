import { Injectable } from '@angular/core';

import type { CreatePurchaseOrderLineRequest } from '../../features/purchase-orders/services/purchase-order.service';
import { KeyValueIndexedDbStore } from './indexeddb.util';

export interface PurchaseOrderDraftRecord {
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

@Injectable({ providedIn: 'root' })
export class PurchaseOrderDraftIndexedDbService {
  private readonly store = new KeyValueIndexedDbStore<PurchaseOrderDraftRecord>(
    'intelibill-purchase-order-drafts',
    1,
    'purchase-order-drafts',
    'shopId',
  );

  async loadDraft(shopId: string): Promise<PurchaseOrderDraftRecord | null> {
    return shopId ? this.store.get(shopId) : null;
  }

  async saveDraft(record: PurchaseOrderDraftRecord): Promise<void> {
    if (!record.shopId) {
      return;
    }
    await this.store.put({
      ...record,
      updatedAt: new Date().toISOString(),
    } satisfies PurchaseOrderDraftRecord);
  }

  async clearDraft(shopId: string): Promise<void> {
    if (!shopId) {
      return;
    }
    await this.store.delete(shopId);
  }
}
