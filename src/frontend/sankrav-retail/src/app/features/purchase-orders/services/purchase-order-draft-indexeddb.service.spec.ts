import { TestBed } from '@angular/core/testing';
import { IDBFactory } from 'fake-indexeddb';
import { vi } from 'vitest';

import {
  PurchaseOrderDraftIndexedDbService,
  type PurchaseOrderDraftRecord,
} from '../../../core/storage/purchase-order-draft-indexeddb.service';

describe('PurchaseOrderDraftIndexedDbService', () => {
  let service: PurchaseOrderDraftIndexedDbService;

  const makeRecord = (overrides: Partial<PurchaseOrderDraftRecord> = {}): PurchaseOrderDraftRecord => ({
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
  });

  beforeEach(() => {
    vi.stubGlobal('indexedDB', new IDBFactory());
    TestBed.configureTestingModule({
      providers: [PurchaseOrderDraftIndexedDbService],
    });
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
    // Seed a legacy v1 database with an unscoped shop-only draft.
    await new Promise<void>((resolve, reject) => {
      const open = indexedDB.open('intelibill-purchase-order-drafts', 1);
      open.onupgradeneeded = () => {
        open.result.createObjectStore('purchase-order-drafts', { keyPath: 'shopId' });
      };
      open.onsuccess = () => {
        const db = open.result;
        const tx = db.transaction('purchase-order-drafts', 'readwrite');
        tx.objectStore('purchase-order-drafts').put({ shopId: 'shop-1', notes: 'Legacy unscoped' });
        tx.oncomplete = () => {
          db.close();
          resolve();
        };
        tx.onerror = () => reject(tx.error);
      };
      open.onerror = () => reject(open.error);
    });

    expect(await service.loadDraft('user-1', 'shop-1', null)).toBeNull();
    await service.saveDraft(makeRecord({ userId: 'user-1', shopId: 'shop-1', purchaseOrderId: null, notes: 'Fresh v2' }));
    expect((await service.loadDraft('user-1', 'shop-1', null))?.notes).toBe('Fresh v2');
  });
});
