import { TestBed } from '@angular/core/testing';
import { IDBFactory } from 'fake-indexeddb';
import { vi } from 'vitest';

import {
  PurchaseOrderDraftIndexedDbService,
  type PurchaseOrderDraftRecord,
} from '../../../core/storage/purchase-order-draft-indexeddb.service';

function makeRecord(overrides: Partial<PurchaseOrderDraftRecord> = {}): PurchaseOrderDraftRecord {
  return {
    userId: 'user-1',
    shopId: 'shop-1',
    purchaseOrderId: null,
    supplier: { id: 's1', name: 'Supplier A' },
    orderDate: '2026-06-01',
    expectedDeliveryDate: null,
    supplierReferenceNumber: null,
    notes: 'Notes here',
    lines: [{ itemId: 'item-1', description: 'Line A', expectedQuantity: 5, unitCost: 10 }],
    updatedAt: '',
    ...overrides,
  };
}

function seedLegacyV1Draft(shopId: string, notes: string): Promise<void> {
  return new Promise<void>((resolve, reject) => {
    const open = indexedDB.open('sankrav-retail-purchase-order-drafts', 1);
    open.onupgradeneeded = () => {
      open.result.createObjectStore('purchase-order-drafts', { keyPath: 'shopId' });
    };
    open.onsuccess = () => {
      const db = open.result;
      const tx = db.transaction('purchase-order-drafts', 'readwrite');
      tx.objectStore('purchase-order-drafts').put({ shopId, notes });
      tx.oncomplete = () => {
        db.close();
        resolve();
      };
      tx.onerror = () => reject(tx.error);
    };
    open.onerror = () => reject(open.error);
  });
}

describe('PurchaseOrderDraftIndexedDbService', () => {
  let service: PurchaseOrderDraftIndexedDbService;

  beforeEach(() => {
    vi.stubGlobal('indexedDB', new IDBFactory());
    TestBed.configureTestingModule({ providers: [PurchaseOrderDraftIndexedDbService] });
    service = TestBed.inject(PurchaseOrderDraftIndexedDbService);
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it('saves, loads, and clears scoped drafts independently per user and purchase order', async () => {
    await service.saveDraft(makeRecord({ userId: 'user-1', shopId: 'shop-1', purchaseOrderId: null, notes: 'New PO' }));
    await service.saveDraft(makeRecord({ userId: 'user-1', shopId: 'shop-1', purchaseOrderId: 'po-1', notes: 'Edit PO 1' }));
    await service.saveDraft(makeRecord({ userId: 'user-2', shopId: 'shop-1', purchaseOrderId: null, notes: 'User 2 PO' }));

    expect((await service.loadDraft('user-1', 'shop-1', null))?.notes).toBe('New PO');
    expect((await service.loadDraft('user-1', 'shop-1', 'po-1'))?.notes).toBe('Edit PO 1');
    expect((await service.loadDraft('user-2', 'shop-1', null))?.notes).toBe('User 2 PO');

    await service.clearDraft('user-1', 'shop-1', 'po-1');
    expect(await service.loadDraft('user-1', 'shop-1', 'po-1')).toBeNull();
    expect((await service.loadDraft('user-1', 'shop-1', null))?.notes).toBe('New PO');
    expect((await service.loadDraft('user-2', 'shop-1', null))?.notes).toBe('User 2 PO');
  });

  it('migrates from unscoped v1 store to v2 by dropping legacy unscoped records', async () => {
    await seedLegacyV1Draft('shop-1', 'Legacy unscoped');

    expect(await service.loadDraft('user-1', 'shop-1', null)).toBeNull();
    await service.saveDraft(makeRecord({ userId: 'user-1', shopId: 'shop-1', purchaseOrderId: null, notes: 'Fresh v2' }));
    expect((await service.loadDraft('user-1', 'shop-1', null))?.notes).toBe('Fresh v2');
  });

  it('rejects with a blocked message instead of hanging when an older tab blocks the upgrade', async () => {
    vi.stubGlobal('indexedDB', {
      open: vi.fn(() => {
        const req = {
          onupgradeneeded: null as null | (() => void),
          onblocked: null as null | (() => void),
          onsuccess: null as null | (() => void),
          onerror: null as null | (() => void),
          result: { close: vi.fn() },
          error: null,
        };
        queueMicrotask(() => req.onblocked?.());
        return req;
      }),
    });

    await expect(service.loadDraft('user-1', 'shop-1', null)).rejects.toThrow(
      'Purchase order drafts are open in an older tab; reload it to continue.',
    );
  });
});
