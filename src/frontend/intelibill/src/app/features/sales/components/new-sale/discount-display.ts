import { Pipe, type PipeTransform } from '@angular/core';

import {
  MONEY_SCALE,
  PERCENT_SCALE,
  QUANTITY_SCALE,
  fromScaled,
  percentOf,
  roundDiv,
  toScaled,
} from '../../services/offline-money.math';
import type { SalePreviewDto, SalePreviewLineDto, SellableDto } from '../../services/sale.models';

export function batchOfferPercent(row: SellableDto): number {
  if (row.kind !== 'Goods' || row.sellability?.allowed === false || (row.availableQuantity ?? row.quantity) <= 0) {
    return 0;
  }
  return row.configuredBatchRulePercentage ?? 0;
}

/** Quote one unit on the same tax basis as the picker price. Checkout prices the actual quantity. */
@Pipe({ name: 'batchOffer' })
export class BatchOfferPipe implements PipeTransform {
  transform(row: SellableDto | null, noGst: boolean) {
    if (row?.kind !== 'Goods') return null;
    const percent = batchOfferPercent(row);
    if (percent <= 0) return null;

    const price = toScaled(row.salesPrice, MONEY_SCALE);
    const tax = row.taxIncluded && !noGst ? toScaled(row.taxRatePercent, PERCENT_SCALE) : 0n;
    const base = roundDiv(price * 10_000n, 10_000n + tax);
    const discount = percentOf(base, toScaled(percent, PERCENT_SCALE));
    const saving = discount + percentOf(discount, tax);
    return {
      percent,
      saving: fromScaled(saving, MONEY_SCALE),
      price: fromScaled(price > saving ? price - saving : 0n, MONEY_SCALE),
    };
  }
}

// Compare the preview's final line total with the shelf total including tax, as on the invoice.
function originalPaise(line: SalePreviewLineDto): bigint {
  if (line.isPriceIncludingTax) {
    return roundDiv(toScaled(line.salesPrice, MONEY_SCALE) * toScaled(line.quantity, QUANTITY_SCALE), 1_000n);
  }
  const base = toScaled(line.preTaxAmountBeforeDiscount, MONEY_SCALE);
  return base + percentOf(base, toScaled(line.taxRatePercent, PERCENT_SCALE));
}

function savedPaise(line: SalePreviewLineDto): bigint {
  if (!(line.itemDiscountAmount > 0 || line.saleDiscountAmount > 0)) return 0n;
  const saving = originalPaise(line) - toScaled(line.lineTotalAmount, MONEY_SCALE);
  return saving > 0n ? saving : 0n;
}

@Pipe({ name: 'saleSavings' })
export class SaleSavingsPipe implements PipeTransform {
  transform(preview: SalePreviewDto | null): number {
    if (!preview?.totalDiscountAmount) return 0;
    return fromScaled(preview.lines.reduce((sum, line) => sum + savedPaise(line), 0n), MONEY_SCALE);
  }
}

@Pipe({ name: 'originalLineTotal' })
export class OriginalLineTotalPipe implements PipeTransform {
  transform(line: SalePreviewLineDto | null): number | null {
    return line && savedPaise(line) > 0n ? fromScaled(originalPaise(line), MONEY_SCALE) : null;
  }
}
