/* eslint-disable max-lines -- Splitting the suite changes Vitest module isolation and test execution order. */
import { ShopGstCatalogueContextService } from '../../../shared/gst/shop-gst-catalogue-context.service';
import { LocalizationService } from '../../../core/i18n/localization.service';
import { expiryPolicyState, knownExpiryPolicyProviders } from '../../../../tests/expiry/expiry-policy.providers';
import { HttpErrorResponse } from '@angular/common/http';
import { IDBFactory } from 'fake-indexeddb';
import { computed, signal } from '@angular/core';
import type { ComponentFixture } from '@angular/core/testing';
import { TestBed } from '@angular/core/testing';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { of, Subject } from 'rxjs';
import { ExpiryPolicyService } from '../../expiry/services/expiry-policy.service';
import { describe, expect, it, beforeEach, afterEach, vi } from 'vitest';

import { IbConfirmService } from '@sankrav.retail/ui';
import { OperatingAccessHintService } from '../../billing/status/operating-access-hint.service';
import { ShopContextService } from '../../../core/context/shop-context.service';
import { ReceivingDraftService } from '../services/receiving-draft.service';
import type { ReceivingOperationState } from '../services/receiving.models';
import { receivingKey } from '../services/receiving.models';
import { PurchaseOrdersFacade } from '../state/purchase-orders.facade';
import { ProductCatalogSyncService } from '../../../core/services/product-catalog-sync.service';
import { InventoryBatchDefaultsService } from '../../inventory/services/inventory-batch-defaults.service';
import { InventoryService } from '../../inventory/services/inventory.service';
import type { PurchaseOrderDetail } from '../services/purchase-order.service';
import { ReceivePurchaseOrderDialogComponent } from './receive-purchase-order-dialog.component';
import { requiredValue } from '../../../../../tests/helpers/required-value';

const order: PurchaseOrderDetail = {
  purchaseOrderId: 'po-1',
  purchaseOrderNumber: 'PO-2026-000001',
  status: 'Placed',
  supplierId: null,
  supplierName: null,
  supplierReference: null,
  receivedQuantity: 0,
  orderDate: null,
  expectedDeliveryDate: null,
  supplierReferenceNumber: null,
  notes: null,
  lines: [
    {
      lineId: 'line-1',
      itemId: 'item-1',
      description: 'Widget',
      expectedQuantity: 5,
      receivedQuantity: 2,
      remainingQuantity: 3,
      unitCost: 10,
      lineTotal: 50,
    },
    {
      lineId: 'line-2',
      itemId: 'item-2',
      description: 'Complete line',
      expectedQuantity: 2,
      receivedQuantity: 2,
      remainingQuantity: 0,
      unitCost: 4,
      lineTotal: 8,
    },
  ],
  expectedTotal: 58,
  createdAt: '2026-06-01T00:00:00Z',
  cancellationReason: null,
};

beforeEach(() => {
  TestBed.configureTestingModule({
    providers: [{ provide: LocalizationService, useValue: { currentLanguage: () => 'en-IN' } }],
  });
});

// eslint-disable-next-line max-lines-per-function -- Keep Vitest registration order and the shared suite scope intact.
describe('ReceivePurchaseOrderDialogComponent', () => {
  const noGst = signal(false);
  const lookupProfile = signal<object | null>({});
  let fixture: ComponentFixture<ReceivePurchaseOrderDialogComponent>;
  /** Every dialog a test created: each one's last draft save must land before the next test's IndexedDB. */
  let created: ComponentFixture<ReceivePurchaseOrderDialogComponent>[] = [];
  const createDialog = (): ComponentFixture<ReceivePurchaseOrderDialogComponent> => {
    const next = TestBed.createComponent(ReceivePurchaseOrderDialogComponent);
    created.push(next);
    return next;
  };
  let batchSequence: number;
  const batchDefaults = {
    generateBatchNumber: vi.fn(() => {
      batchSequence += 1;
      return `BN-${batchSequence}`;
    }),
    lookupHsn: vi.fn(() =>
      Promise.resolve({
        suggestions: [{ hsnCode: '0401', gstRate: 18 }],
      }),
    ),
    getAutoTaxRatePercent: vi.fn(() => 18),
  };
  const inventoryService = {
    generateItemBarcode: vi.fn(() => of({ barcode: 'GEN-PO-001' })),
  };
  const catalogSync = {
    catalogEntries: signal([
      { itemId: 'item-1', name: 'Widget', barcode: 'IT-PO-001' },
      { itemId: 'item-2', name: 'Complete line', barcode: 'IT-PO-002' },
    ]),
    filterByBarcode: vi.fn((query: string) =>
      catalogSync
        .catalogEntries()
        .filter((entry) => entry.barcode.toLowerCase().startsWith(query.toLowerCase())),
    ),
  };

  const results = signal<Record<string, ReceivingOperationState>>({});
  const facade = {
    receivingState: (c: Parameters<typeof receivingKey>[0]) => results()[receivingKey(c)] ?? null,
    checkReceipt: vi.fn(),
  };
  const confirmService = {
    confirm: vi.fn(() => Promise.resolve(true)),
    respond: vi.fn(),
  };

  beforeEach(async () => {
    noGst.set(false);
    lookupProfile.set({});
    vi.stubGlobal('indexedDB', new IDBFactory());
    results.set({});
    batchSequence = 0;
    batchDefaults.generateBatchNumber.mockClear();
    batchDefaults.lookupHsn.mockClear();
    batchDefaults.getAutoTaxRatePercent.mockClear();
    inventoryService.generateItemBarcode.mockReset();
    inventoryService.generateItemBarcode.mockReturnValue(of({ barcode: 'GEN-PO-001' }));
    catalogSync.catalogEntries.set([
      { itemId: 'item-1', name: 'Widget', barcode: 'IT-PO-001' },
      { itemId: 'item-2', name: 'Complete line', barcode: 'IT-PO-002' },
    ]);
    catalogSync.filterByBarcode.mockClear();
    confirmService.confirm.mockReset();
    confirmService.confirm.mockResolvedValue(true);
    confirmService.respond.mockClear();

    TestBed.configureTestingModule({
      imports: [
        ReceivePurchaseOrderDialogComponent,
        receiptTranslations(),
      ],
      providers: [
        { provide: ShopGstCatalogueContextService, useValue: {
          noGst, salesHsnLookupContext: computed(() => noGst() ? null : lookupProfile()),
          isRegularShop: signal(false), minHsnDigits: signal(4),
        } },
        ...knownExpiryPolicyProviders(),
        { provide: PurchaseOrdersFacade, useValue: facade },
        { provide: IbConfirmService, useValue: confirmService },
        { provide: InventoryBatchDefaultsService, useValue: batchDefaults },
        { provide: InventoryService, useValue: inventoryService },
        { provide: ProductCatalogSyncService, useValue: catalogSync },
      ],
    });

    TestBed.inject(ShopContextService).initialize({ userId: 'user-1', shopId: 'shop-1' });
    fixture = createDialog();
    fixture.componentRef.setInput('order', order);
    fixture.componentRef.setInput('visible', true);
    fixture.detectChanges();
    await vi.waitFor(() =>
      expect((fixture.componentInstance as unknown as { loading: () => boolean }).loading()).toBe(
        false,
      ),
    );
    await fixture.whenStable();
    fixture.detectChanges();
  });

  const receiptEnTranslations = {
    inventory: {
      barcode: 'Barcode',
      openScanner: 'Open scanner',
      generateBarcode: 'Generate',
      generateBarcodeReplaceConfirm: 'Replace current barcode?',
      confirmReplace: 'Replace',
      keepCurrentBarcode: 'Keep current',
      generateBarcodeError: 'Generate barcode failed',
    },
    purchaseOrders: {
      actions: { cancel: 'Cancel', receive: 'Receive' },
      receiveDialog: {
        title: 'Receive purchase order',
        line: 'Line',
        selectLine: 'Select line',
        barcode: 'Barcode',
        batchNumber: 'Batch number',
        generateBatchNumber: 'Generate batch number',
        quantity: 'Units received',
        totalPurchaseCost: 'Total purchase cost',
        mrp: 'MRP/unit',
        salesPrice: 'Sale price/unit',
        taxRate: 'Tax rate',
        lookupTaxRate: 'Lookup tax rate',
        expiryDate: 'Expiry date',
        manufacturingDate: 'Manufacturing date',
        reference: 'Reference',
        notes: 'Notes',
        searchLines: 'Search by product name',
        taxIncluded: 'Tax included',
        purchaseTaxIncluded: 'Purchase tax included',
        quantityOverRemaining: 'Quantity cannot exceed remaining quantity.',
        addLine: 'Add line',
        removeLine: 'Remove',
        duplicateLine: 'Duplicate line',
        reviewPricingSummary: 'MRP {{ mrp }} · Sale price {{ salesPrice }}',
        missingPricingTitle: 'Missing MRP or selling price',
        missingPricingBannerOne:
          'MRP or selling price has not been entered for 1 lot. ' +
          'This will impact sales and the sale price will show as 0 at the time of sale.',
        missingPricingBannerMany:
          'MRP or selling price has not been entered for {{ count }} lots. ' +
          'This will impact sales and the sale price will show as 0 at the time of sale.',
        missingPricingMessageOne:
          'You have not entered the MRP or selling price for 1 lot. ' +
          'This will impact sales, and the sale price will show as 0 at the time of sale. ' +
          'Do you still want to proceed?',
        missingPricingMessageMany:
          'You have not entered the MRP or selling price for {{ count }} lots. ' +
          'This will impact sales, and the sale price will show as 0 at the time of sale. ' +
          'Do you still want to proceed?',
        missingPricingConfirm: 'Proceed anyway',
        missingPricingCancel: 'Edit prices',
        validation: {
          lineRequired: 'Select a purchase order line.',
          barcodeRequired: 'Enter or generate a barcode.',
          barcodeTooLong: 'Barcode must be 120 characters or fewer.',
          batchRequired: 'Enter or generate a batch number.',
          batchTooLong: 'Batch number must be 80 characters or fewer.',
          totalCostInvalid: 'Enter a valid total purchase cost (0 or more).',
          mrpInvalid: 'Enter a valid MRP/unit (0 or more).',
          salesPriceInvalid: 'Enter a valid sale price/unit (0 or more).',
          salesPriceExceedsMrp: 'Sale price/unit cannot exceed MRP/unit.',
          taxRateInvalid: 'Enter a tax rate between 0 and 100%.',
          atLeastOneUnit: 'Enter a received quantity of at least 1 for at least one lot.',
        },
      },
    },
    common: { close: 'Close' },
  };

  function receiptTranslations() {
    return TranslocoTestingModule.forRoot({
      langs: { en: receiptEnTranslations },
      translocoConfig: {
        defaultLang: 'en',
        availableLangs: ['en'],
      },
      preloadLangs: true,
    });
  }

  afterEach(async () => {
    // Destroying a dialog flushes its draft on a queue of IndexedDB writes. Wait for those writes while
    // this test's database is still stubbed: on a slow runner they would otherwise land in the next
    // test's database under the same owner and PO, and its saves would refuse the moved revision.
    for (const dialog of created) {
      dialog.destroy();
      await (dialog.componentInstance as unknown as { saveQueue: Promise<void> }).saveQueue;
    }
    created = [];
    TestBed.resetTestingModule();
    vi.unstubAllGlobals();
  });

  it('initializes one receipt row for each receivable PO line', async () => {
    const twoLineOrder: PurchaseOrderDetail = {
      ...order,
      lines: [order.lines[0], { ...order.lines[1], receivedQuantity: 0, remainingQuantity: 2 }],
    };
    fixture.componentRef.setInput('order', { ...twoLineOrder, purchaseOrderId: 'po-2' });
    fixture.detectChanges();
    await vi.waitFor(() =>
      expect((fixture.componentInstance as unknown as { loading: () => boolean }).loading()).toBe(
        false,
      ),
    );
    await fixture.whenStable();
    fixture.detectChanges();
    const component = fixture.componentInstance as unknown as {
      receivableLines: readonly { lineId: string }[];
      lines: {
        controls: Array<{
          controls: {
            purchaseOrderLineId: { value: string };
            batchNumber: { value: string };
            quantity: { value: number };
            totalPurchaseCost: { value: number };
          };
        }>;
      };
      remainingFor: (lineId: string) => number;
    };

    expect(component.receivableLines.map((line) => line.lineId)).toEqual(['line-1', 'line-2']);
    expect(component.remainingFor('line-1')).toBe(3);
    expect(component.remainingFor('line-2')).toBe(2);
    expect(component.lines.controls[0].controls.purchaseOrderLineId.value).toBe('line-1');
    expect(component.lines.controls[0].controls.quantity.value).toBe(3);
    expect(component.lines.controls[0].controls.totalPurchaseCost.value).toBe(30);
    expect(component.lines.controls[1].controls.purchaseOrderLineId.value).toBe('line-2');
    expect(component.lines.controls[1].controls.quantity.value).toBe(2);
    expect(component.lines.controls[1].controls.totalPurchaseCost.value).toBe(8);
  });

  it('renders the shared inventory barcode field for each receipt row', () => {
    expect(document.querySelectorAll('app-inventory-barcode-field').length).toBe(1);
  });

  it('filters visible receipt rows by product name search without removing form rows', async () => {
    const twoLineOrder: PurchaseOrderDetail = {
      ...order,
      lines: [
        order.lines[0],
        { ...order.lines[1], description: 'Rapha 11', receivedQuantity: 0, remainingQuantity: 2 },
      ],
    };
    fixture.componentRef.setInput('order', { ...twoLineOrder, purchaseOrderId: 'po-2' });
    fixture.detectChanges();
    await vi.waitFor(() =>
      expect((fixture.componentInstance as unknown as { loading: () => boolean }).loading()).toBe(
        false,
      ),
    );
    await fixture.whenStable();
    fixture.detectChanges();
    const component = fixture.componentInstance as unknown as {
      lines: { length: number };
    };

    const searchInput = document.querySelector<HTMLInputElement>('[data-testid="receive-line-search"]');
    expect(searchInput).toBeTruthy();
    expect(document.querySelectorAll('[data-testid="receipt-row"]').length).toBe(2);

    requiredValue(searchInput).value = 'rapha';
    requiredValue(searchInput).dispatchEvent(new Event('input'));
    fixture.detectChanges();

    expect(component.lines.length).toBe(2);
    const visibleRows = document.querySelectorAll('[data-testid="receipt-row"]');
    expect(visibleRows.length).toBe(1);
    const select = visibleRows[0].querySelector('select') as HTMLSelectElement;
    expect(select.selectedOptions[0]?.textContent?.trim()).toBe('Rapha 11');
  });

  it('looks up the PO line tax using inventory batch defaults', async () => {
    const component = fixture.componentInstance as unknown as {
      lines: { controls: Array<{ controls: { taxRatePercent: { value: number } } }> };
    };

    await fixture.whenStable();

    expect(batchDefaults.lookupHsn).toHaveBeenCalledWith('Widget');
    expect(batchDefaults.getAutoTaxRatePercent).toHaveBeenCalled();
    expect(component.lines.controls[0].controls.taxRatePercent.value).toBe(18);
  });

  it('can regenerate the batch number for a receipt row', () => {
    const component = fixture.componentInstance as unknown as {
      generateBatchNumber: (index: number) => void;
      lines: { controls: Array<{ controls: { batchNumber: { value: string } } }> };
    };

    component.generateBatchNumber(0);

    expect(component.lines.controls[0].controls.batchNumber.value).toBe('BN-3');
  });

  it('prevents submission when quantity exceeds remaining quantity', () => {
    const component = fixture.componentInstance as unknown as {
      receive: { emit: ReturnType<typeof vi.fn> };
      lines: { controls: Array<{ patchValue: (value: unknown) => void }> };
      remainingError: () => boolean;
    };
    const emitSpy = vi.spyOn(component.receive, 'emit');

    component.lines.controls[0].patchValue({
      quantity: 4,
      batchNumber: 'BATCH-1',
      totalPurchaseCost: 40,
      mrp: 12,
      salesPrice: 11,
    });
    fixture.detectChanges();

    expect(component.remainingError()).toBe(true);
    (fixture.componentInstance as unknown as { submit: () => void }).submit();
    expect(emitSpy).not.toHaveBeenCalled();
  });

  it('enforces inbound inventory constraints on receipt rows', () => {
    const component = fixture.componentInstance as unknown as {
      lines: {
        controls: Array<{
          patchValue: (value: unknown) => void;
          valid: boolean;
          hasError: (error: string) => boolean;
          controls: {
            barcode: { valid: boolean };
            taxRatePercent: { hasError: (error: string) => boolean };
          };
        }>;
      };
    };
    const line = component.lines.controls[0];

    line.patchValue({
      barcode: 'B'.repeat(120),
      batchNumber: 'B'.repeat(80),
      quantity: 1,
      totalPurchaseCost: 10,
      mrp: 100,
      salesPrice: 101,
      taxRatePercent: 101,
    });

    expect(line.controls.barcode.valid).toBe(true);
    expect(line.hasError('salesPriceExceedsMrp')).toBe(true);
    expect(line.controls.taxRatePercent.hasError('max')).toBe(true);

    line.patchValue({ barcode: 'B'.repeat(121) });
    expect(line.controls.barcode.valid).toBe(false);
  });

  it('emits one-line receive payload with trimmed optional fields', async () => {
    const component = fixture.componentInstance as unknown as {
      receive: { emit: ReturnType<typeof vi.fn> };
      form: { patchValue: (value: unknown) => void };
      lines: { controls: Array<{ patchValue: (value: unknown) => void }> };
      submit: () => Promise<void>;
    };
    const emitSpy = vi.spyOn(component.receive, 'emit');

    component.form.patchValue({
      referenceNumber: ' REF-1 ',
      notes: ' Dock 2 ',
    });
    component.lines.controls[0].patchValue({
      barcode: ' IT-PO-001 ',
      batchNumber: ' BATCH-1 ',
      quantity: 2,
      totalPurchaseCost: 20,
      mrp: 14,
      salesPrice: 12,
      taxRatePercent: 5,
      taxIncluded: true,
      purchaseTaxIncluded: false,
      expiryDate: new Date(2026, 11, 31),
      manufacturingDate: null,
    });
    await component.submit();

    expect(emitSpy).toHaveBeenCalledWith(
      expect.objectContaining({
        payload: expect.objectContaining({
          referenceNumber: 'REF-1',
          notes: 'Dock 2',
          receivedAt: null,
          lines: [
            {
              clientLineId: expect.any(String),
              purchaseOrderLineId: 'line-1',
              barcode: 'IT-PO-001',
              batchNumber: 'BATCH-1',
              quantity: 2,
              totalPurchaseCost: 20,
              mrp: 14,
              salesPrice: 12,
              taxRatePercent: 5,
              taxIncluded: true,
              purchaseTaxIncluded: false,
              expiryDate: '2026-12-31',
              manufacturingDate: null,
            },
          ],
        }),
      }),
    );
  });

  it('emits a multi-line payload from prepopulated receipt rows', async () => {
    const twoLineOrder: PurchaseOrderDetail = {
      ...order,
      lines: [order.lines[0], { ...order.lines[1], receivedQuantity: 0, remainingQuantity: 2 }],
    };
    fixture.componentRef.setInput('order', { ...twoLineOrder, purchaseOrderId: 'po-2' });
    fixture.detectChanges();
    await vi.waitFor(() =>
      expect((fixture.componentInstance as unknown as { loading: () => boolean }).loading()).toBe(
        false,
      ),
    );
    await fixture.whenStable();
    fixture.detectChanges();
    const component = fixture.componentInstance as unknown as {
      receive: { emit: ReturnType<typeof vi.fn> };
      lines: { controls: Array<{ patchValue: (value: unknown) => void }> };
      submit: () => Promise<void>;
    };
    const emitSpy = vi.spyOn(component.receive, 'emit');

    component.lines.controls[0].patchValue({
      batchNumber: 'BATCH-1',
      quantity: 1,
      totalPurchaseCost: 10,
      mrp: 12,
      salesPrice: 11,
    });
    component.lines.controls[0].patchValue({ barcode: 'IT-PO-001' });
    component.lines.controls[1].patchValue({
      barcode: 'IT-PO-002',
      batchNumber: 'BATCH-2',
      quantity: 2,
      totalPurchaseCost: 8,
      mrp: 6,
      salesPrice: 5,
    });
    await component.submit();

    expect(emitSpy.mock.calls[0][0].payload.lines).toEqual([
      expect.objectContaining({
        purchaseOrderLineId: 'line-1',
        barcode: 'IT-PO-001',
        batchNumber: 'BATCH-1',
      }),
      expect.objectContaining({
        purchaseOrderLineId: 'line-2',
        barcode: 'IT-PO-002',
        batchNumber: 'BATCH-2',
      }),
    ]);
  });

  it('uses native date inputs for receipt dates', () => {
    expect(document.querySelectorAll('input[type="date"]').length).toBe(2);
    expect(document.querySelector('p-datepicker')).toBeNull();
  });
  it.each([Infinity, -Infinity, NaN, -1])('blocks an invalid cost of %s without crashing totals or splitting', async cost => {
    const c = fixture.componentInstance;
    c['lines'].at(0).controls.totalPurchaseCost.setValue(cost);
    expect(c['grid']()).toMatchObject({ blocked: 1, cost: 0 });
    c['splitLot'](0);
    expect(c['lines'].length).toBe(1);
    const send = vi.spyOn(c.receive, 'emit');
    await c['submit']();
    expect(send).not.toHaveBeenCalled();
  });

  it('rejects an invalid stored cost without losing the editable lot', async () => {
    const c = fixture.componentInstance;
    const draft = c['editable']();
    const line = { ...draft.lines[0], totalPurchaseCost: 'invalid' as unknown as number };
    c['restore']({ ...draft, lines: [line] });
    c['lines'].updateValueAndValidity();
    expect(c['grid']()).toMatchObject({ blocked: 1, cost: 0 });
    c['splitLot'](0);
    expect(c['lines'].length).toBe(1);
    c['lines'].at(0).controls.totalPurchaseCost.setValue(12);
    expect(c['grid']()).toMatchObject({ blocked: 0, cost: 12 });
  });

  it.each([-3, 2.5, NaN, Infinity])('excludes quantity %s from totals and sibling limits', invalid => {
    const c = fixture.componentInstance;
    c['addLine']();
    c['lines'].at(0).patchValue({ quantity: 4, totalPurchaseCost: 40 });
    c['lines'].at(1).patchValue({ quantity: invalid, totalPurchaseCost: 100 });
    expect(c['grid']()).toMatchObject({ units: 4, items: 1, cost: 40, blocked: 2 });
    expect(c['grid']().rows[0]).toMatchObject({ over: true, status: 'invalid' });
    c['lines'].at(0).patchValue({ quantity: 3, totalPurchaseCost: 30 });
    expect(c['grid']().rows[0].status).toBe('ready');
    expect(c['grid']().blocked).toBe(1);
  });

  it('updates cached grid validity after GST rules resolve without saving a synthetic edit', async () => {
    const c = fixture.componentInstance;
    c['lines'].at(0).controls.taxRatePercent.setValue(120);
    expect(c['grid']().blocked).toBe(1);
    await c['saveQueue'];
    const save = vi.spyOn(TestBed.inject(ReceivingDraftService), 'save');
    for (const exempt of [true, false]) {
      noGst.set(exempt);
      c['grid'](); // Simulate a template read before the validator effect runs.
      fixture.detectChanges();
      expect(c['grid']().blocked).toBe(exempt ? 0 : 1);
    }
    await c['saveQueue'];
    expect(save).not.toHaveBeenCalled();
  });

  it('keeps review locked through access and expiry checks and returns to editing on failure', async () => {
    const c = fixture.componentInstance;
    c['lines'].at(0).patchValue({ mrp: 15, salesPrice: 12 });
    const policy = new Subject<typeof expiryPolicyState>();
    const read = vi.spyOn(TestBed.inject(ExpiryPolicyService), 'read').mockReturnValueOnce(policy);
    const refresh = vi.spyOn(TestBed.inject(OperatingAccessHintService), 'refresh').mockResolvedValueOnce(true);
    c['reviewing'].set(true);
    const send = vi.spyOn(c.receive, 'emit');
    const pending = c['submit']();
    expect(c['reviewing']()).toBe(true);
    await vi.waitFor(() => expect(read).toHaveBeenCalled());
    fixture.detectChanges();
    expect(document.querySelector('.review')).toBeTruthy();
    expect(document.querySelector('.review p')).toBeNull();
    expect(c['frozen']()).toBe(true);
    expect(c['canClose']()).toBe(false);
    await c['submit']();
    expect(refresh).toHaveBeenCalledTimes(1);
    policy.next({ ...expiryPolicyState, effectivePolicy: { ...expiryPolicyState.effectivePolicy, expiryRequired: true } });
    await pending;
    expect(c['reviewing']()).toBe(false);
    expect(c['frozen']()).toBe(false);
    expect(c['errorMessage']()).toBe('expiry.receiptRequired');
    expect(send).not.toHaveBeenCalled();
  });

  it('disables generation and replacement when access is withdrawn', () => {
    const c = fixture.componentInstance;
    c['requestGeneration'](0, 'barcode');
    TestBed.inject(OperatingAccessHintService).reportRowRefusal('Licence.Expired', requiredValue(c['owner']));
    fixture.detectChanges();
    for (const selector of ['.generate-barcode-button', '.replace .ib-btn--primary']) {
      expect(requiredValue(document.querySelector<HTMLButtonElement>(selector)).disabled).toBe(true);
    }
    expect(document.querySelector('.replace [role="switch"]')).toBeTruthy();
  });

  it('uses a safe label for a missing order line and guards the split control', () => {
    const c = fixture.componentInstance;
    const row = c['lines'].at(0);
    c['expanded'].set(row.controls.clientLineId.value);
    for (const patch of [{ quantity: 2.5 }, { quantity: 2, totalPurchaseCost: Infinity }, { totalPurchaseCost: -1 }]) {
      row.patchValue(patch);
      fixture.detectChanges();
      expect(requiredValue(document.querySelector<HTMLButtonElement>('.lot-actions button')).disabled).toBe(true);
    }
    row.patchValue({ quantity: 2, totalPurchaseCost: 5 });
    fixture.detectChanges();
    expect(requiredValue(document.querySelector<HTMLButtonElement>('.lot-actions button')).disabled).toBe(false);
    row.controls.purchaseOrderLineId.setValue('unavailable');
    fixture.detectChanges();
    expect(requiredValue(document.querySelector('.expand')).getAttribute('aria-label')).not.toContain('undefined');
  });

  it('rounds additional lot defaults to paise like the original lot', () => {
    const c = fixture.componentInstance;
    fixture.componentRef.setInput('order', { ...order, lines: [{ ...order.lines[0], unitCost: 1.005 }] });
    fixture.detectChanges();
    c['addLine']();
    expect(c['lines'].at(1).controls.totalPurchaseCost.value).toBe(1.01);
  });

  it('keeps split cost, quantity and stable identities when one lot is skipped and restored', async () => {
    const c = fixture.componentInstance;
    const first = c['lines'].at(0);
    first.controls.totalPurchaseCost.setValue(10.01);
    first.controls.totalPurchaseCost.markAsDirty();
    c['splitLot'](0);
    const second = c['lines'].at(1);
    expect(first.controls.quantity.value).toBe(2);
    expect(second.controls.quantity.value).toBe(1);
    expect(first.controls.totalPurchaseCost.value).toBe(6.67);
    expect(second.controls.totalPurchaseCost.value).toBe(3.34);
    expect(c['grid']()).toMatchObject({ items: 1, units: 3, cost: 10.01, blocked: 0, exceptions: 0 });
    expect(first.controls.clientLineId.value).not.toBe(second.controls.clientLineId.value);
    second.patchValue({ quantity: 0, barcode: '', batchNumber: '' });
    expect(c['grid']()).toMatchObject({ items: 1, units: 2, cost: 6.67, blocked: 0, exceptions: 2 });
    const emit = vi.spyOn(c.receive, 'emit');
    await c['submit']();
    expect(emit.mock.calls[0][0]?.payload.lines).toHaveLength(1);
    expect(emit.mock.calls[0][0]?.payload.lines[0].clientLineId).toBe(first.controls.clientLineId.value);
    const record = await TestBed.inject(ReceivingDraftService).load({ userId: 'user-1', shopId: 'shop-1' }, order.purchaseOrderId);
    expect(record?.draft.lines[1]).toMatchObject({ quantity: 0, clientLineId: second.controls.clientLineId.value });
    expect(record?.pending?.payload.lines).toEqual(emit.mock.calls[0][0]?.payload.lines);
  });

  it('refuses an empty receipt and distinguishes blank input from an explicit zero', async () => {
    const c = fixture.componentInstance;
    const emit = vi.spyOn(c.receive, 'emit');
    const quantity = requiredValue(document.querySelector<HTMLInputElement>('input[formcontrolname="quantity"]'));
    quantity.value = '';
    quantity.dispatchEvent(new Event('input'));
    expect(c['grid']()).toMatchObject({ blocked: 1, items: 0, units: 0, cost: 0 });
    quantity.value = '0';
    quantity.dispatchEvent(new Event('input'));
    expect(c['grid']()).toMatchObject({ blocked: 0, items: 0 });
    await c['submit']();
    expect(emit).not.toHaveBeenCalled();
  });

  it('confirms before replacing an existing barcode and generates both fields on the chosen lot', async () => {
    const c = fixture.componentInstance;
    const row = c['lines'].at(0);
    const previous = row.controls.batchNumber.value;
    c['requestGeneration'](0, 'both');
    expect(c['replacing']()).toBe(row.controls.clientLineId.value);
    expect(inventoryService.generateItemBarcode).not.toHaveBeenCalled();
    c['runGeneration'](0, 'both');
    await vi.waitFor(() => expect(row.controls.barcode.value).toBe('GEN-PO-001'));
    expect(row.controls.batchNumber.value).not.toBe(previous);
    expect(row.controls.batchNumber.dirty).toBe(true);
  });

  it('keeps the entire receipt in totals when searching by batch or barcode', () => {
    const c = fixture.componentInstance;
    c['splitLot'](0);
    const lot = c['lines'].at(1);
    lot.patchValue({ barcode: 'SKU-B', batchNumber: 'LOT-B' });
    for (const term of ['sku-b', 'lot-b']) {
      c['lineSearch'].set(term);
      expect(c['filteredRows']().map(entry => entry.index)).toEqual([1]);
      expect(c['grid']()).toMatchObject({ units: 3, cost: 30 });
    }
    lot.controls.batchNumber.setValue(c['lines'].at(0).controls.batchNumber.value);
    expect(c['duplicateLotError']()).toBe(true);
    expect(c['grid']().blocked).toBe(2);
  });

  it('accepts grouped lots 4 + 6, rejects 6 + 6, and preserves each row ID on removal', async () => {
    const c = fixture.componentInstance;
    fixture.componentRef.setInput('order', {
      ...order,
      lines: [{ ...order.lines[0], remainingQuantity: 10 }],
    });
    fixture.detectChanges();
    c['lines'].at(0).patchValue({ quantity: 4, batchNumber: 'A' });
    const firstId = c['lines'].at(0).controls.clientLineId.value;
    c['addLine']();
    c['lines'].at(1).patchValue({ quantity: 6, batchNumber: 'B' });
    const secondId = c['lines'].at(1).controls.clientLineId.value;
    expect(c['remainingError']()).toBe(false);
    expect(c['duplicateLotError']()).toBe(false); // Same product barcode on both lots is valid.
    c['lines'].at(0).controls.quantity.setValue(6);
    expect(c['remainingError']()).toBe(true);
    c['removeLine'](0);
    expect(c['lines'].at(0).controls.clientLineId.value).toBe(secondId);
    expect(secondId).not.toBe(firstId);
  });

  it('resumes an unregistered PO lot and freezes only the purchase facts and final price', async () => {
    const original = fixture.componentInstance;
    original['lines'].at(0).patchValue({
      batchNumber: 'draft-lot',
      totalPurchaseCost: 118,
      mrp: 200,
      salesPrice: 150,
      taxRatePercent: 18,
      taxIncluded: true,
      purchaseTaxIncluded: true,
    });
    await original['hide']();
    noGst.set(true);
    batchDefaults.lookupHsn.mockClear();
    const resumed = createDialog();
    resumed.componentRef.setInput('order', order);
    resumed.componentRef.setInput('visible', true);
    resumed.detectChanges();
    await vi.waitFor(() => expect(resumed.componentInstance['loading']()).toBe(false));
    resumed.detectChanges();

    expect(document.querySelector('input[formcontrolname="taxRatePercent"]')).toBeNull();
    expect(batchDefaults.lookupHsn).not.toHaveBeenCalled();
    const emit = vi.spyOn(resumed.componentInstance.receive, 'emit');
    await resumed.componentInstance['submit']();

    expect(emit.mock.calls[0]?.[0]?.payload.lines[0]).toMatchObject({
      batchNumber: 'draft-lot', taxRatePercent: 0, taxIncluded: false,
      totalPurchaseCost: 118, purchaseTaxIncluded: true, salesPrice: 150,
    });
  });

  it('preserves every edited field and client ID when the same PO refreshes', async () => {
    const c = fixture.componentInstance;
    c['form'].patchValue({ referenceNumber: 'REF', notes: 'notes' });
    c['lines'].at(0).patchValue({
      quantity: 2,
      totalPurchaseCost: 3,
      mrp: 4,
      salesPrice: 2,
      taxRatePercent: 6,
      taxIncluded: true,
      purchaseTaxIncluded: false,
      expiryDate: new Date(2027, 4, 21),
      manufacturingDate: new Date(2026, 4, 20),
    });
    const before = c['form'].getRawValue();
    fixture.componentRef.setInput('order', {
      ...order,
      lines: [{ ...order.lines[0], remainingQuantity: 2, unitCost: 99 }],
    });
    fixture.detectChanges();
    expect(c['form'].getRawValue()).toEqual(before);
    expect(c['remainingFor']('line-1')).toBe(2);
    await c['hide']();
    const record = await TestBed.inject(ReceivingDraftService).load(
      { userId: 'user-1', shopId: 'shop-1' },
      'po-1',
    );
    expect(requiredValue(record).draft.lines[0].expiryDate).toBe('2027-05-21');
    expect(requiredValue(record).draft.notes).toBe('notes');
  });

  it('refuses invalid receipt date order before freezing or sending the PO group', async () => {
    const c = fixture.componentInstance;
    const emitted = vi.spyOn(c.receive, 'emit');
    const row = c['lines'].at(0);
    row.patchValue({
      quantity: 1,
      expiryDate: new Date(2026, 10, 8),
      manufacturingDate: new Date(2026, 10, 9),
    });
    row.controls.expiryDate.markAsTouched();
    c['onGridInteraction']();
    expect(c['grid']().blocked).toBe(1);
    expect(c['canSubmit']()).toBe(false);
    expect(c['errorsFor'](row.controls.clientLineId.value)).toContainEqual({
      field: 'expiryDate',
      messageKey: 'expiry.dateOrder',
    });
    await c['submit']();
    expect(emitted).not.toHaveBeenCalled();
    expect(c['frozen']()).toBe(false);
  });

  it('stays open on submission and rejection; only a matching confirmed operation closes it', async () => {
    const c = fixture.componentInstance;
    const emitted = vi.spyOn(c.receive, 'emit');
    const closed = vi.spyOn(c.closed, 'emit');
    c['lines'].at(0).controls.quantity.setValue(1);
    await c['submit']();
    expect(c.visible).toBe(true);
    expect(closed).not.toHaveBeenCalled();
    const command = requiredValue(emitted.mock.calls[0][0]);
    results.set({
      [receivingKey({ ...command.correlation, operationId: 'other' })]: {
        correlation: { ...command.correlation, operationId: 'other' },
        status: 'confirmed',
        errorMessage: '',
        rowErrors: [],
      },
    });
    fixture.detectChanges();
    expect(closed).not.toHaveBeenCalled();
    await TestBed.inject(ReceivingDraftService).settle(
      command.correlation.scope,
      'po-1',
      command.correlation.operationId,
      'rejected',
    );
    results.set({
      [receivingKey(command.correlation)]: {
        correlation: command.correlation,
        status: 'rejected',
        errorMessage: 'purchaseOrders.receiving.invalidRow',
        rowErrors: [
          {
            clientLineId: command.payload.lines[0].clientLineId,
            field: 'quantity',
            code: 'Quantity',
            messageKey: 'purchaseOrders.receiving.invalidQuantity',
          },
        ],
      },
    });
    fixture.detectChanges();
    await vi.waitFor(() => expect(c['loading']()).toBe(false));
    expect(c['form'].enabled).toBe(true);
    expect(c.visible).toBe(true);
    expect(c['errorsFor'](requiredValue(command.payload.lines[0].clientLineId))).toHaveLength(1);
    await c['submit']();
    const next = requiredValue(emitted.mock.calls[1][0]);
    await TestBed.inject(ReceivingDraftService).settle(
      next.correlation.scope,
      'po-1',
      next.correlation.operationId,
      'confirmed',
    );
    results.set({
      [receivingKey(next.correlation)]: {
        correlation: next.correlation,
        status: 'confirmed',
        errorMessage: '',
        rowErrors: [],
      },
    });
    fixture.detectChanges();
    await vi.waitFor(() => expect(closed).toHaveBeenCalled());
  });

  it('reopens an uncertain final receipt on a Received PO and retries the byte-equivalent frozen payload', async () => {
    const c = fixture.componentInstance;
    const emitted = vi.spyOn(c.receive, 'emit');
    c['lines'].at(0).patchValue({
      quantity: 3,
      batchNumber: 'final',
      taxIncluded: true,
      purchaseTaxIncluded: false,
    });
    await c['submit']();
    const command = requiredValue(emitted.mock.calls[0][0]);
    fixture.destroy();
    fixture = createDialog();
    fixture.componentRef.setInput('order', {
      ...order,
      status: 'Received',
      lines: [{ ...order.lines[0], remainingQuantity: 0, unitCost: 999 }],
    });
    fixture.componentRef.setInput('visible', true);
    fixture.detectChanges();
    const restored = fixture.componentInstance;
    await vi.waitFor(() => expect(restored['loading']()).toBe(false));
    expect(restored['status']()).toBe('unknown');
    expect(restored['form'].disabled).toBe(true);
    const replay = vi.spyOn(restored.receive, 'emit');
    restored['retryReceipt']();
    expect(JSON.stringify(requiredValue(replay.mock.calls[0][0]).payload)).toBe(JSON.stringify(command.payload));
    expect(requiredValue(replay.mock.calls[0][0]).correlation.operationId).toBe(command.correlation.operationId);
  });

  it.each([false, true])(
    'handles a trading refusal during preparation (claimed by another tab: %s)',
    async (claimed) => {
      const c = fixture.componentInstance;
      const scope = requiredValue(TestBed.inject(ShopContextService).scope());
      const drafts = TestBed.inject(ReceivingDraftService);
      const prepare = drafts.prepare.bind(drafts);
      let recordPrepared!: (record: Awaited<ReturnType<typeof prepare>>) => void;
      const prepared = new Promise<Awaited<ReturnType<typeof prepare>>>((resolve) => {
        recordPrepared = resolve;
      });
      let resume!: () => void;
      const paused = new Promise<void>((resolve) => {
        resume = resolve;
      });
      vi.spyOn(drafts, 'prepare').mockImplementationOnce(async (...args) => {
        const record = await prepare(...args);
        recordPrepared(record);
        await paused;
        return record;
      });

      c['form'].patchValue({ referenceNumber: 'REF', notes: 'Keep this draft' });
      c['lines'].at(0).patchValue({ quantity: 1, batchNumber: 'PRESERVED-LOT' });
      const fields = c['form'].getRawValue();
      const emit = vi.spyOn(c.receive, 'emit');
      const submitting = c['submit']();
      const reservation = requiredValue((await prepared).pending);
      if (claimed) {
        await new ReceivingDraftService().claimRecovery(
          scope, order.purchaseOrderId, reservation.operationId, reservation.payload,
        );
      }
      TestBed.inject(OperatingAccessHintService).reportRowRefusal('Licence.Expired', scope);
      resume();
      await submitting;

      expect(emit).not.toHaveBeenCalled();
      expect(c['form'].getRawValue()).toEqual(fields);
      expect(c['status']()).toBe(claimed ? 'unknown' : 'editing');
      await c['hide']();
      expect(c.visible).toBe(false);
      fixture.componentRef.setInput('visible', false);
      fixture.detectChanges();
      fixture.componentRef.setInput('visible', true);
      fixture.detectChanges();
      await vi.waitFor(() => expect(c['loading']()).toBe(false));

      const record = await drafts.load(scope, order.purchaseOrderId);
      expect(record?.draft.notes).toBe('Keep this draft');
      expect(c['form'].getRawValue()).toEqual(fields);
      expect(record?.pending).toEqual(claimed ? { ...reservation, status: 'unknown' } : null);
      expect(c['status']()).toBe(claimed ? 'unknown' : 'editing');
    },
  );

  it('sends nothing when prepare storage fails and keeps the edited fields visible', async () => {
    const c = fixture.componentInstance;
    const emitted = vi.spyOn(c.receive, 'emit');
    vi.spyOn(TestBed.inject(ReceivingDraftService), 'prepare').mockRejectedValueOnce(
      new Error('quota'),
    );
    c['form'].controls.notes.setValue('keep this');
    await c['submit']();
    expect(emitted).not.toHaveBeenCalled();
    expect(c['form'].controls.notes.value).toBe('keep this');
    expect(c['errorMessage']()).toBe('purchaseOrders.receiving.storageError');
    expect(c.visible).toBe(true);
  });

  it('flushes drafts on deliberate leave, blocks in-flight work and detaches late responses', async () => {
    const c = fixture.componentInstance;
    const context = TestBed.inject(ShopContextService);
    c['form'].controls.notes.setValue('saved before switch');
    expect(await context.prepareToLeave()).toEqual({ ok: true });
    expect(
      requiredValue((await TestBed.inject(ReceivingDraftService).load(requiredValue(context.scope()), 'po-1'))).draft.notes,
    ).toBe('saved before switch');
    const mutation = context.beginMutation();
    expect(await context.prepareToLeave()).toEqual({ ok: false, reason: 'mutation-in-flight' });
    mutation.release();
    const emitted = vi.spyOn(c.receive, 'emit');
    await c['submit']();
    const command = requiredValue(emitted.mock.calls[0][0]);
    context.transition(null, 'sign-out', () => {});
    results.set({
      [receivingKey(command.correlation)]: {
        correlation: command.correlation,
        status: 'confirmed',
        errorMessage: '',
        rowErrors: [],
      },
    });
    fixture.detectChanges();
    expect(c['form'].disabled).toBe(true);
    expect(
      requiredValue(requiredValue((await TestBed.inject(ReceivingDraftService).load(command.correlation.scope, 'po-1')))
        .pending).operationId,
    ).toBe(command.correlation.operationId);
  });

  it('ignores late tax defaults after manual edits or row removal', async () => {
    const c = fixture.componentInstance;
    let finish!: (value: { suggestions: { hsnCode: string; gstRate: number }[] }) => void;
    batchDefaults.lookupHsn.mockReturnValueOnce(
      new Promise((resolve) => {
        finish = resolve;
      }),
    );
    c['lookupTaxForLine'](0);
    c['lines'].at(0).controls.taxRatePercent.setValue(7);
    c['lines'].at(0).controls.taxRatePercent.markAsDirty();
    finish({ suggestions: [{ hsnCode: '0401', gstRate: 18 }] });
    await fixture.whenStable();
    expect(c['lines'].at(0).controls.taxRatePercent.value).toBe(7);
    c['addLine']();
    batchDefaults.lookupHsn.mockReturnValueOnce(
      new Promise((resolve) => {
        finish = resolve;
      }),
    );
    c['lookupTaxForLine'](0);
    c['removeLine'](0);
    c['lines'].at(0).controls.taxRatePercent.setValue(9);
    finish({ suggestions: [{ hsnCode: '0401', gstRate: 18 }] });
    await fixture.whenStable();
    expect(c['lines'].at(0).controls.taxRatePercent.value).toBe(9);
  });
  it('pending_receiving_escape_preserves_intent and keeps an active write open', async () => {
    const c = fixture.componentInstance;
    const emitted = vi.spyOn(c.receive, 'emit');
    await c['submit']();
    expect(c['status']()).toBe('sending');
    const dialog = document.querySelector('[role="dialog"]') as HTMLElement;
    dialog.dispatchEvent(
      new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true }),
    );
    await c['hide']();
    expect(c.visible).toBe(true);
    const command = requiredValue(emitted.mock.calls[0][0]);
    expect(
      requiredValue(requiredValue((await TestBed.inject(ReceivingDraftService).load(command.correlation.scope, 'po-1')))
        .pending).payload,
    ).toEqual(command.payload);
  });
  it('allows Escape after an unknown outcome and restores its exact durable intent on reopen', async () => {
    const c = fixture.componentInstance;
    const storage = TestBed.inject(ReceivingDraftService);
    const emitted = vi.spyOn(c.receive, 'emit');
    await c['submit']();
    const command = requiredValue(emitted.mock.calls[0][0]);
    await storage.settleFailure(
      command.correlation.scope,
      'po-1',
      command.correlation.operationId,
      new Error('lost response'),
      false,
    );
    results.set({
      [receivingKey(command.correlation)]: {
        correlation: command.correlation,
        status: 'unknown',
        errorMessage: 'purchaseOrders.receiving.unknown',
        rowErrors: [],
      },
    });
    fixture.detectChanges();
    await vi.waitFor(() => expect(c['loading']()).toBe(false));
    document
      .querySelector('[role="dialog"]')
      ?.dispatchEvent(
        new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true }),
      );
    await vi.waitFor(() => expect(c.visible).toBe(false));
    fixture.componentRef.setInput('visible', false);
    fixture.detectChanges();
    fixture.componentRef.setInput('visible', true);
    fixture.detectChanges();
    await vi.waitFor(() => expect(c['loading']()).toBe(false));
    expect(c['status']()).toBe('unknown');
    expect(c['form'].disabled).toBe(true);
    const replay = vi.spyOn(c.receive, 'emit');
    c['retryReceipt']();
    expect(replay.mock.calls.at(-1)?.[0]?.payload).toEqual(command.payload);
    expect(replay.mock.calls.at(-1)?.[0]?.correlation.operationId).toBe(
      command.correlation.operationId,
    );
  });
  it('Escape awaits the existing draft flush and refuses closure when storage fails', async () => {
    const c = fixture.componentInstance;
    let rejectSave!: (reason: unknown) => void;
    const save = vi.spyOn(TestBed.inject(ReceivingDraftService), 'save').mockImplementationOnce(
      () =>
        new Promise((_resolve, reject) => {
          rejectSave = reject;
        }),
    );
    document
      .querySelector('[role="dialog"]')
      ?.dispatchEvent(
        new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true }),
      );
    await vi.waitFor(() => expect(save).toHaveBeenCalled());
    expect(c.visible).toBe(true);
    rejectSave(new Error('storage unavailable'));
    await vi.waitFor(() =>
      expect(c['errorMessage']()).toBe('purchaseOrders.receiving.storageError'),
    );
    expect(c.visible).toBe(true);
  });
  it('does not let delayed confirmation cleanup close or mutate a reopened dialog lifetime', async () => {
    const c = fixture.componentInstance;
    const storage = TestBed.inject(ReceivingDraftService);
    const emitted = vi.spyOn(c.receive, 'emit');
    await c['submit']();
    const command = requiredValue(emitted.mock.calls[0][0]);
    await storage.settle(
      command.correlation.scope,
      'po-1',
      command.correlation.operationId,
      'confirmed',
    );
    const tombstone = requiredValue((await storage.load(command.correlation.scope, 'po-1')));
    let finish!: (value: typeof tombstone) => void;
    vi.spyOn(storage, 'load').mockImplementationOnce(
      () =>
        new Promise((resolve) => {
          finish = resolve;
        }),
    );
    results.set({
      [receivingKey(command.correlation)]: {
        correlation: command.correlation,
        status: 'confirmed',
        errorMessage: '',
        rowErrors: [],
      },
    });
    fixture.detectChanges();
    await vi.waitFor(() => expect(finish).toBeDefined());
    await c['hide']();
    fixture.componentRef.setInput('visible', false);
    fixture.detectChanges();
    fixture.componentRef.setInput('visible', true);
    fixture.detectChanges();
    await vi.waitFor(() => expect(c['loading']()).toBe(false));
    const before = c['form'].getRawValue();
    const closed = vi.spyOn(c.closed, 'emit');
    finish(tombstone);
    await new Promise((resolve) => setTimeout(resolve, 25));
    fixture.detectChanges();
    expect(c.visible).toBe(true);
    expect(closed).not.toHaveBeenCalled();
    expect(c['form'].getRawValue()).toEqual(before);
  });

  it.each(['pending', 'mismatched', 'missing', 'read-failed'])(
    'does not close or clear work for an unproved durable confirmation (%s)',
    async (mode) => {
      const c = fixture.componentInstance;
      const emitted = vi.spyOn(c.receive, 'emit');
      const closed = vi.spyOn(c.closed, 'emit');
      await c['submit']();
      const command = requiredValue(emitted.mock.calls[0][0]);
      const storage = TestBed.inject(ReceivingDraftService);
      const stored = requiredValue((await storage.load(command.correlation.scope, 'po-1')));
      if (mode === 'mismatched')
        vi.spyOn(storage, 'load').mockResolvedValueOnce({
          ...stored,
          pending: null,
          confirmedOperationId: 'another-operation',
        });
      if (mode === 'missing') vi.spyOn(storage, 'load').mockResolvedValueOnce(null);
      if (mode === 'read-failed')
        vi.spyOn(storage, 'load').mockRejectedValueOnce(new Error('storage read failed'));
      results.set({
        [receivingKey(command.correlation)]: {
          correlation: command.correlation,
          status: 'confirmed',
          errorMessage: '',
          rowErrors: [],
        },
      });
      fixture.detectChanges();
      await new Promise((resolve) => setTimeout(resolve, 25));
      expect(c.visible).toBe(true);
      expect(closed).not.toHaveBeenCalled();
      expect(
        requiredValue(requiredValue((await TestBed.inject(ReceivingDraftService).load(command.correlation.scope, 'po-1')))
          .pending).operationId,
      ).toBe(command.correlation.operationId);
    },
  );

  it('closes after exact confirmation even if another tab already cleaned its tombstone', async () => {
    const c = fixture.componentInstance;
    const storage = TestBed.inject(ReceivingDraftService);
    const emitted = vi.spyOn(c.receive, 'emit');
    await c['submit']();
    const command = requiredValue(emitted.mock.calls[0][0]);
    await storage.settle(
      command.correlation.scope,
      'po-1',
      command.correlation.operationId,
      'confirmed',
    );
    await new ReceivingDraftService().clearConfirmed(
      command.correlation.scope,
      'po-1',
      command.correlation.operationId,
    );
    const closed = vi.spyOn(c.closed, 'emit');
    results.set({
      [receivingKey(command.correlation)]: {
        correlation: command.correlation,
        status: 'confirmed',
        errorMessage: '',
        rowErrors: [],
      },
    });
    fixture.detectChanges();
    await vi.waitFor(() => expect(closed).toHaveBeenCalledOnce());
    expect(
      await storage.isConfirmed(command.correlation.scope, 'po-1', command.correlation.operationId),
    ).toBe(true);
  });

  it('keeps exact durable confirmation when cleanup fails, while safely closing its own dialog', async () => {
    const c = fixture.componentInstance;
    const storage = TestBed.inject(ReceivingDraftService);
    const emitted = vi.spyOn(c.receive, 'emit');
    await c['submit']();
    const command = requiredValue(emitted.mock.calls[0][0]);
    await storage.settle(
      command.correlation.scope,
      'po-1',
      command.correlation.operationId,
      'confirmed',
    );
    vi.spyOn(storage, 'clearConfirmed').mockRejectedValueOnce(new Error('cleanup failed'));
    results.set({
      [receivingKey(command.correlation)]: {
        correlation: command.correlation,
        status: 'confirmed',
        errorMessage: '',
        rowErrors: [],
      },
    });
    fixture.detectChanges();
    await vi.waitFor(() => expect(c.visible).toBe(false));
    expect(requiredValue((await storage.load(command.correlation.scope, 'po-1'))).confirmedOperationId).toBe(
      command.correlation.operationId,
    );
    await expect(
      storage.prepare(
        command.correlation.scope,
        'po-1',
        { referenceNumber: '', notes: '', receivedAt: null, lines: [] },
        0,
      ),
    ).rejects.toThrow();
  });

  it('keeps the UI frozen after a retry miss and preserves edited B when unrelated A confirms', async () => {
    const c = fixture.componentInstance;
    const emitted = vi.spyOn(c.receive, 'emit');
    const storage = TestBed.inject(ReceivingDraftService);
    c['form'].controls.notes.setValue('B draft remains');
    const before = c['form'].getRawValue();
    const unrelated = {
      scope: requiredValue(TestBed.inject(ShopContextService).scope()),
      purchaseOrderId: 'po-A',
      operationId: 'op-A',
    };
    results.set({
      [receivingKey(unrelated)]: {
        correlation: unrelated,
        status: 'confirmed',
        errorMessage: '',
        rowErrors: [],
      },
    });
    fixture.detectChanges();
    expect(c['form'].getRawValue()).toEqual(before);
    expect(c.visible).toBe(true);
    await c['submit']();
    const command = requiredValue(emitted.mock.calls[0][0]);
    await storage.settleFailure(
      command.correlation.scope,
      'po-1',
      command.correlation.operationId,
      new Error('lost response'),
      false,
    );
    await storage.settleFailure(
      command.correlation.scope,
      'po-1',
      command.correlation.operationId,
      new HttpErrorResponse({ status: 404 }),
      true,
    );
    results.set({
      [receivingKey(command.correlation)]: {
        correlation: command.correlation,
        status: 'unknown',
        errorMessage: 'purchaseOrders.receiving.unknown',
        rowErrors: [],
      },
    });
    fixture.detectChanges();
    await vi.waitFor(() => expect(c['loading']()).toBe(false));
    expect(c['form'].disabled).toBe(true);
    expect(c.visible).toBe(true);
    expect(requiredValue(requiredValue((await storage.load(command.correlation.scope, 'po-1'))).pending).payload).toEqual(
      command.payload,
    );
  });

  it('safely cleans an exact restored confirmation on manual close so later receipts remain possible', async () => {
    const c = fixture.componentInstance;
    const storage = TestBed.inject(ReceivingDraftService);
    const emitted = vi.spyOn(c.receive, 'emit');
    await c['submit']();
    const command = requiredValue(emitted.mock.calls[0][0]);
    await storage.settle(
      command.correlation.scope,
      'po-1',
      command.correlation.operationId,
      'confirmed',
    );
    fixture.destroy();
    fixture = createDialog();
    fixture.componentRef.setInput('order', order);
    fixture.componentRef.setInput('visible', true);
    fixture.detectChanges();
    const restored = fixture.componentInstance;
    await vi.waitFor(() => expect(restored['loading']()).toBe(false));
    expect(restored['status']()).toBe('confirmed');
    await restored['hide']();
    expect(await storage.load(command.correlation.scope, 'po-1')).toBeNull();
    expect(
      await storage.isConfirmed(command.correlation.scope, 'po-1', command.correlation.operationId),
    ).toBe(true);
  });

  it('warns and requires confirmation before receiving when MRP or sale price is missing', async () => {
    const c = fixture.componentInstance;
    const emitted = vi.spyOn(c.receive, 'emit');

    // Both MRP and sale price default to 0.
    c['reviewing'].set(true);
    fixture.detectChanges();
    const warning = document.querySelector('[data-testid="missing-pricing-warning"]');
    expect(warning?.textContent).toContain('sale price will show as 0');

    confirmService.confirm.mockResolvedValueOnce(false);
    await c['submit']();
    expect(confirmService.confirm).toHaveBeenCalledWith(
      expect.objectContaining({
        title: 'Missing MRP or selling price',
        message: expect.stringContaining('sale price will show as 0'),
        confirmLabel: 'Proceed anyway',
        cancelLabel: 'Edit prices',
      }),
    );
    expect(emitted).not.toHaveBeenCalled();
    expect(c['reviewing']()).toBe(false);
    expect(c['expanded']()).toBe(c['lines'].at(0).controls.clientLineId.value);

    // Providing only MRP while sale price remains 0 still warns and requires confirmation.
    c['lines'].at(0).patchValue({ mrp: 20, salesPrice: 0 });
    fixture.detectChanges();
    confirmService.confirm.mockResolvedValueOnce(true);
    await c['submit']();
    expect(confirmService.confirm).toHaveBeenCalledTimes(2);
    expect(emitted).toHaveBeenCalledTimes(1);
  });

  it('skips missing-price confirmation when all active lots have MRP and sale price and ignores skipped lots', async () => {
    const c = fixture.componentInstance;
    const emitted = vi.spyOn(c.receive, 'emit');
    c['splitLot'](0);
    c['lines'].at(0).patchValue({ mrp: 25, salesPrice: 20 });
    c['lines'].at(1).patchValue({ quantity: 0, mrp: 0, salesPrice: 0 });
    c['reviewing'].set(true);
    fixture.detectChanges();

    expect(document.querySelector('[data-testid="missing-pricing-warning"]')).toBeNull();
    await c['submit']();
    expect(confirmService.confirm).not.toHaveBeenCalled();
    expect(emitted).toHaveBeenCalledTimes(1);
  });

  it('reports the count of lots missing pricing when multiple active lots omit prices', async () => {
    const c = fixture.componentInstance;
    c['splitLot'](0);
    c['lines'].at(0).patchValue({ mrp: 0, salesPrice: 0 });
    c['lines'].at(1).patchValue({ mrp: 30, salesPrice: 0 });
    c['reviewing'].set(true);
    fixture.detectChanges();

    const warning = document.querySelector('[data-testid="missing-pricing-warning"]');
    expect(warning?.textContent).toContain('2 lots');

    confirmService.confirm.mockResolvedValueOnce(false);
    await c['submit']();
    expect(confirmService.confirm).toHaveBeenCalledWith(
      expect.objectContaining({
        message: expect.stringContaining('2 lots'),
      }),
    );
  });

  it('hides inline errors on untouched rows until the field is interacted with', async () => {
    fixture.destroy();
    catalogSync.catalogEntries.set([]);
    const dialog = createDialog();
    dialog.componentRef.setInput('order', { ...order, purchaseOrderId: 'po-missing-barcode' });
    dialog.componentRef.setInput('visible', true);
    dialog.detectChanges();
    await vi.waitFor(() => expect(dialog.componentInstance['loading']()).toBe(false));
    dialog.detectChanges();

    expect(dialog.componentInstance['grid']().blocked).toBe(1);
    expect(document.querySelectorAll('.row-errors .ib-field__error')).toHaveLength(0);

    const missingRow = dialog.componentInstance['lines'].at(0);
    missingRow.controls.barcode.markAsTouched();
    dialog.componentInstance['onGridInteraction']();
    dialog.detectChanges();
    expect(document.querySelector('.row-errors')?.textContent).toContain('Enter or generate a barcode.');
  });

  it('displays inline client-side validation errors with aria-invalid and clears them once fixed', () => {
    const c = fixture.componentInstance;
    const row = c['lines'].at(0);
    row.patchValue({ mrp: 0, salesPrice: 120, taxRatePercent: 150 });
    row.controls.salesPrice.markAsDirty();
    row.controls.taxRatePercent.markAsDirty();
    fixture.detectChanges();

    const errors = Array.from(document.querySelectorAll('.row-errors .ib-field__error')).map(
      (node) => node.textContent?.trim(),
    );
    expect(errors).toContain('Sale price/unit cannot exceed MRP/unit.');
    expect(errors).toContain('Enter a tax rate between 0 and 100%.');
    expect(
      document.querySelector('input[formcontrolname="salesPrice"]')?.getAttribute('aria-invalid'),
    ).toBe('true');
    expect(
      document.querySelector('input[formcontrolname="taxRatePercent"]')?.getAttribute('aria-invalid'),
    ).toBe('true');

    row.patchValue({ mrp: 150, salesPrice: 120, taxRatePercent: 5 });
    fixture.detectChanges();

    expect(document.querySelectorAll('.row-errors .ib-field__error')).toHaveLength(0);
    expect(
      document.querySelector('input[formcontrolname="salesPrice"]')?.getAttribute('aria-invalid'),
    ).toBeNull();
  });

  it('auto-populates tax rate from PO line defaults including 0% exempt items without HSN lookup', async () => {
    batchDefaults.lookupHsn.mockClear();
    const dialog = createDialog();
    dialog.componentRef.setInput('order', {
      ...order,
      purchaseOrderId: 'po-saved-tax',
      lines: [
        { ...order.lines[0], defaultTaxRatePercent: 5 },
        { ...order.lines[1], receivedQuantity: 0, remainingQuantity: 2, defaultTaxRatePercent: 0 },
      ],
    });
    dialog.componentRef.setInput('visible', true);
    dialog.detectChanges();
    await vi.waitFor(() => expect(dialog.componentInstance['loading']()).toBe(false));
    await dialog.whenStable();

    expect(dialog.componentInstance['lines'].at(0).controls.taxRatePercent.value).toBe(5);
    expect(dialog.componentInstance['lines'].at(1).controls.taxRatePercent.value).toBe(0);
    expect(batchDefaults.lookupHsn).not.toHaveBeenCalled();
  });

  it('toggles tax inclusion switches in expanded lot details via their labels', () => {
    const c = fixture.componentInstance;
    const row = c['lines'].at(0);
    c['expanded'].set(row.controls.clientLineId.value);
    fixture.detectChanges();

    const taxSwitch = requiredValue(
      document.querySelector<HTMLInputElement>('input[formcontrolname="taxIncluded"]'),
    );
    const purchaseTaxSwitch = requiredValue(
      document.querySelector<HTMLInputElement>('input[formcontrolname="purchaseTaxIncluded"]'),
    );
    taxSwitch.click();
    purchaseTaxSwitch.click();
    fixture.detectChanges();

    expect(row.controls.taxIncluded.value).toBe(true);
    expect(row.controls.purchaseTaxIncluded.value).toBe(true);
  });
});
