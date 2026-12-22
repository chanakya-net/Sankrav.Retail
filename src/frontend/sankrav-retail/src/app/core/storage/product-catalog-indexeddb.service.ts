import { Injectable } from '@angular/core';

import { KeyValueIndexedDbStore } from './indexeddb.util';

export interface ProductCatalogEntry {
  readonly itemId: string;
  readonly name: string;
  readonly barcode: string;
}

interface CatalogRecord {
  readonly shopId: string;
  readonly items: readonly ProductCatalogEntry[];
  readonly syncedAt: string;
}

@Injectable({ providedIn: 'root' })
export class ProductCatalogIndexedDbService {
  private readonly store = new KeyValueIndexedDbStore<CatalogRecord>(
    'sankrav-retail-product-catalog',
    1,
    'product-catalog',
    'shopId',
  );

  async getCatalog(shopId: string): Promise<readonly ProductCatalogEntry[]> {
    if (!shopId) {
      return [];
    }
    const record = await this.store.get(shopId);
    return record?.items ?? [];
  }

  async saveCatalog(shopId: string, items: readonly ProductCatalogEntry[]): Promise<void> {
    if (!shopId) {
      return;
    }
    await this.store.put({ shopId, items, syncedAt: new Date().toISOString() });
  }

  async clearCatalog(shopId: string): Promise<void> {
    if (!shopId) {
      return;
    }
    await this.store.delete(shopId);
  }
}
