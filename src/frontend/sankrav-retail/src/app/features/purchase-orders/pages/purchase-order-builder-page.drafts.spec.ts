import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, provideRouter } from '@angular/router';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { of } from 'rxjs';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import { AuthService } from '../../../core/auth/auth.service';
import type { LocalizedError } from '../../../core/i18n/api-error-message.service';
import { LocalizationService } from '../../../core/i18n/localization.service';
import { ShopPermissionsService } from '../../../core/layout/shop-permissions.service';
import { ProductCatalogSyncService } from '../../../core/services/product-catalog-sync.service';
import {
  PurchaseOrderDraftIndexedDbService,
  purchaseOrderDraftKey,
  type PurchaseOrderDraftRecord,
} from '../../../core/storage/purchase-order-draft-indexeddb.service';
import { InventoryService } from '../../inventory/services/inventory.service';
import { SupplierService } from '../../suppliers/services/supplier.service';
import { SuppliersFacade } from '../../suppliers/state/suppliers.facade';
import type { PurchaseOrderDetail } from '../services/purchase-order.service';
import { PurchaseOrdersFacade } from '../state/purchase-orders.facade';
import { PurchaseOrderBuilderPageComponent } from './purchase-order-builder-page.component';

function makeDetail(overrides: Partial<PurchaseOrderDetail> = {}): PurchaseOrderDetail {
  return {
    purchaseOrderId: 'po-1',
    purchaseOrderNumber: 'PO-2026-000001',
    status: 'Draft',
    supplierId: 'supplier-1',
    supplierName: 'Acme Traders',
    supplierReference: 'SUP-REF-001',
    receivedQuantity: 0,
    orderDate: null,
    expectedDeliveryDate: null,
    supplierReferenceNumber: null,
    notes: 'server notes',
    lines: [],
    expectedTotal: 0,
    createdAt: '2026-06-01T00:00:00Z',
    cancellationReason: null,
    ...overrides,
  };
}

function makeDraft(overrides: Partial<PurchaseOrderDraftRecord> = {}): PurchaseOrderDraftRecord {
  return {
    userId: 'user-1',
    shopId: 'shop-1',
    purchaseOrderId: 'po-1',
    supplier: null,
    orderDate: null,
    expectedDeliveryDate: null,
    supplierReferenceNumber: null,
    notes: 'local edit',
    lines: [],
    updatedAt: '2026-06-01T00:00:00Z',
    ...overrides,
  };
}

// eslint-disable-next-line max-lines-per-function -- Keep Vitest suite scope and shared fixtures together.
describe('PurchaseOrderBuilderPageComponent draft lifecycle', () => {
  const selectedOrder = signal<PurchaseOrderDetail | null>(null);
  const session = signal({ activeShopId: 'shop-1', user: { id: 'user-1' } });
  const localizedError = signal<LocalizedError | undefined>(undefined);
  const records = new Map<string, PurchaseOrderDraftRecord>();
  const facade = {
    localizedError,
    selectedOrder,
    isSubmitting: signal(false),
    errorMessage: signal(''),
    loadDetail: vi.fn(),
    updateDraft: vi.fn(),
    createDraft: vi.fn(),
    placeOrder: vi.fn(),
    clearDetail: vi.fn(),
  };
  const storage = {
    loadDraft: vi.fn(
      async (userId: string, shopId: string, purchaseOrderId: string | null = null) =>
        records.get(purchaseOrderDraftKey(userId, shopId, purchaseOrderId)) ?? null,
    ),
    saveDraft: vi.fn(async (record: PurchaseOrderDraftRecord) => {
      records.set(purchaseOrderDraftKey(record.userId, record.shopId, record.purchaseOrderId), record);
    }),
    clearDraft: vi.fn(
      async (userId: string, shopId: string, purchaseOrderId: string | null = null) => {
        records.delete(purchaseOrderDraftKey(userId, shopId, purchaseOrderId));
      },
    ),
  };

  beforeEach(() => {
    selectedOrder.set(null);
    facade.errorMessage.set('');
    records.clear();
    facade.loadDetail.mockReset();
    facade.updateDraft.mockReset();
    storage.loadDraft.mockClear();
    storage.saveDraft.mockClear();
    storage.clearDraft.mockClear();

    TestBed.configureTestingModule({
      imports: [
        PurchaseOrderBuilderPageComponent,
        TranslocoTestingModule.forRoot({ langs: {}, preloadLangs: true }),
      ],
      providers: [
        provideRouter([]),
        { provide: LocalizationService, useValue: { currentLanguage: () => 'en-IN' } },
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: { get: () => 'po-1' } } } },
        { provide: AuthService, useValue: { session } },
        { provide: ShopPermissionsService, useValue: { canManagePurchaseOrders: signal(true) } },
        { provide: PurchaseOrdersFacade, useValue: facade },
        { provide: SuppliersFacade, useValue: { suppliers: signal([]), load: vi.fn() } },
        {
          provide: SupplierService,
          useValue: {
            getDirectory: vi.fn(() => of({ items: [] })),
            getSupplier: vi.fn((id: string) =>
              of({ supplierId: id, name: 'Acme Traders', isActive: true, isSystem: false }),
            ),
          },
        },
        { provide: PurchaseOrderDraftIndexedDbService, useValue: storage },
        {
          provide: ProductCatalogSyncService,
          useValue: { filterByName: () => [], findByName: () => null, upsertEntry: vi.fn() },
        },
        {
          provide: InventoryService,
          useValue: { generateItemBarcode: () => of({ barcode: 'BAR-1' }), addItem: vi.fn() },
        },
      ],
    });
  });

  afterEach(() => {
    TestBed.resetTestingModule();
  });

  it('clears an edited order local draft after server update succeeds and keeps it on failure', async () => {
    const key = purchaseOrderDraftKey('user-1', 'shop-1', 'po-1');
    records.set(key, makeDraft({ supplier: { id: 'supplier-1', name: 'Acme Traders' } }));

    const fixture = TestBed.createComponent(PurchaseOrderBuilderPageComponent);
    fixture.componentInstance.purchaseOrderId = 'po-1';
    await fixture.componentInstance.ngOnInit();
    selectedOrder.set(makeDetail());
    fixture.detectChanges();

    fixture.componentInstance.saveDraft();
    facade.errorMessage.set('purchaseOrders.errors.unableToUpdate');
    fixture.detectChanges();
    expect(records.has(key)).toBe(true);

    facade.errorMessage.set('');
    fixture.componentInstance.saveDraft();
    selectedOrder.set(makeDetail({ notes: 'saved on server' }));
    fixture.detectChanges();
    await Promise.resolve();

    expect(storage.clearDraft).toHaveBeenCalledWith('user-1', 'shop-1', 'po-1');
    expect(records.has(key)).toBe(false);
    expect(fixture.componentInstance.form.controls.notes.value).toBe('saved on server');
  });

  it('clears a stale local draft when the order is no longer a Draft', async () => {
    const key = purchaseOrderDraftKey('user-1', 'shop-1', 'po-1');
    records.set(key, makeDraft({ notes: 'stale edit' }));

    const fixture = TestBed.createComponent(PurchaseOrderBuilderPageComponent);
    fixture.componentInstance.purchaseOrderId = 'po-1';
    const closed: boolean[] = [];
    fixture.componentInstance.closeRequested.subscribe((mutated) => closed.push(mutated));
    await fixture.componentInstance.ngOnInit();

    selectedOrder.set(makeDetail({ status: 'Placed' }));
    fixture.detectChanges();
    await Promise.resolve();

    expect(storage.clearDraft).toHaveBeenCalledWith('user-1', 'shop-1', 'po-1');
    expect(records.has(key)).toBe(false);
    expect(closed).toEqual([true]);
  });

  it('continues loading server detail if IndexedDB is blocked during ngOnInit', async () => {
    storage.loadDraft.mockRejectedValueOnce(
      new Error('Purchase order drafts are open in an older tab; reload it to continue.'),
    );

    const fixture = TestBed.createComponent(PurchaseOrderBuilderPageComponent);
    fixture.componentInstance.purchaseOrderId = 'po-1';
    await expect(fixture.componentInstance.ngOnInit()).resolves.toBeUndefined();

    expect(facade.loadDetail).toHaveBeenCalledWith('po-1');
  });
});
