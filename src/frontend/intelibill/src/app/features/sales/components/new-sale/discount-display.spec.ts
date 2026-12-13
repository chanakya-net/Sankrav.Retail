import { describe, expect, it } from 'vitest';

import { BatchOfferPipe, OriginalLineTotalPipe, SaleSavingsPipe } from './discount-display';
import type { SalePreviewDto, SalePreviewLineDto, SellableGoodsDto } from '../../services/sale.models';

const goods: SellableGoodsDto = {
  kind: 'Goods',
  inventoryBatchId: 'lot',
  barcode: '0123',
  itemName: 'Coffee',
  batchNumber: 'F1',
  quantity: 4,
  salesPrice: 118,
  mrp: 120,
  taxRatePercent: 18,
  taxIncluded: true,
  expiryDate: null,
  configuredBatchRulePercentage: 10,
};

const line: SalePreviewLineDto = {
  ...goods,
  itemId: 'coffee',
  clientLineKey: 'coffee-1',
  quantity: 1,
  costPrice: 60,
  isPriceIncludingTax: true,
  preTaxAmountBeforeDiscount: 100,
  itemDiscountAmount: 10,
  saleDiscountAmount: 0,
  taxableAmount: 90,
  taxAmount: 16.2,
  lineTotalAmount: 106.2,
  maxAllowedItemDiscountFlat: 40,
  maxAllowedItemDiscountPercent: 40,
  configuredBatchRuleId: 'promo',
  configuredBatchRulePercentage: 10,
  hasClientPriceMismatch: false,
};

function preview(lines: SalePreviewLineDto[]): SalePreviewDto {
  return {
    lines,
    totalAmount: 106.2,
    totalTaxableAmount: 90,
    totalTaxAmount: 16.2,
    totalDiscountAmount: 10,
    saleLevelEligibleSubtotal: 90,
    configuredSaleRule: null,
    infos: [],
    warnings: [],
  };
}

describe('Discount display', () => {
  it('quotes the picker unit price on the same tax basis as the original', () => {
    const pipe = new BatchOfferPipe();
    expect(pipe.transform(goods, false)).toEqual({ percent: 10, saving: 11.8, price: 106.2 });
    expect(pipe.transform({ ...goods, salesPrice: 100, taxIncluded: false }, false)?.price).toBe(90);
    expect(pipe.transform({ ...goods, availableQuantity: 0 }, false)).toBeNull();
    expect(pipe.transform({ ...goods, configuredBatchRulePercentage: null }, false)).toBeNull();
  });

  it('includes tax savings and uses the effective preview after an override or a sale-only discount', () => {
    const pipe = new SaleSavingsPipe();
    expect(pipe.transform(preview([line]))).toBe(11.8);
    expect(pipe.transform(preview([{ ...line, itemDiscountAmount: 5, lineTotalAmount: 112.1 }]))).toBe(5.9);
    expect(pipe.transform(preview([{ ...line, itemDiscountAmount: 0, saleDiscountAmount: 10 }]))).toBe(11.8);
    expect(pipe.transform(null)).toBe(0);
  });

  it('compares rounded fractional quantities and ignores configured rules that saved nothing', () => {
    const pipe = new OriginalLineTotalPipe();
    expect(pipe.transform({ ...line, quantity: 0.125, lineTotalAmount: 13.27 })).toBe(14.75);
    expect(pipe.transform({ ...line, isPriceIncludingTax: false })).toBe(118);
    expect(pipe.transform({ ...line, itemDiscountAmount: 0, lineTotalAmount: 118 })).toBeNull();
  });
});
