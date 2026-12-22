import { Injectable } from '@angular/core';

import { isIndexedDbAvailable, KeyValueIndexedDbStore } from '../../../core/storage/indexeddb.util';
import { normalizeQuantity } from '../../../shared/quantity/quantity-input';
import { QUANTITY_SCALE_MAX } from '../../../shared/quantity/quantity-units';

export interface OfflineShadowStockRecord {
  readonly key: string;
  readonly shopId: string;
  readonly deviceId: string;
  readonly inventoryBatchId: string;
  readonly quantity: number;
  readonly updatedAt: string;
}

@Injectable({ providedIn: 'root' })
export class OfflineSalesShadowStockIndexedDbService {
  private readonly store = new KeyValueIndexedDbStore<OfflineShadowStockRecord>(
    'sankrav-retail-offline-shadow-stock',
    1,
    'shadow-stock',
    'key',
  );

  async getQuantity(shopId: string, deviceId: string, inventoryBatchId: string): Promise<number | null> {
    if (!shopId || !deviceId || !inventoryBatchId || !isIndexedDbAvailable()) {
      return null;
    }

    const record = await this.store.get(this.buildKey(shopId, deviceId, inventoryBatchId));
    return record?.quantity ?? null;
  }

  async ensureQuantity(
    shopId: string,
    deviceId: string,
    inventoryBatchId: string,
    initialQuantity: number,
  ): Promise<number> {
    if (!shopId || !deviceId || !inventoryBatchId || !isIndexedDbAvailable()) {
      return Math.max(0, initialQuantity);
    }

    const key = this.buildKey(shopId, deviceId, inventoryBatchId);
    const existing = await this.store.get(key);
    if (existing) return existing.quantity;

    const created: OfflineShadowStockRecord = {
      key,
      shopId,
      deviceId,
      inventoryBatchId,
      quantity: Math.max(0, initialQuantity),
      updatedAt: new Date().toISOString(),
    };
    await this.store.put(created);
    return created.quantity;
  }

  async reduceQuantity(
    shopId: string,
    deviceId: string,
    inventoryBatchId: string,
    quantity: number,
  ): Promise<number> {
    if (!shopId || !deviceId || !inventoryBatchId || !isIndexedDbAvailable()) {
      return 0;
    }

    const current = await this.ensureQuantity(shopId, deviceId, inventoryBatchId, 0);
    // Stored quantities carry at most three decimals; the difference is taken without binary float noise.
    const next = Math.max(0, normalizeQuantity(current - Math.max(0, quantity), QUANTITY_SCALE_MAX));

    await this.store.put({
      key: this.buildKey(shopId, deviceId, inventoryBatchId),
      shopId,
      deviceId,
      inventoryBatchId,
      quantity: next,
      updatedAt: new Date().toISOString(),
    });

    return next;
  }

  private buildKey(shopId: string, deviceId: string, inventoryBatchId: string): string {
    return `${shopId}::${deviceId}::${inventoryBatchId}`;
  }
}
