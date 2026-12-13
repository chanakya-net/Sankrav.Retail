import { Pipe, type PipeTransform } from '@angular/core';

import { paymentMethodLabelKey } from './sale-invoice-document.util';

interface SalePayment {
  readonly paymentMethod: number | string;
  readonly paidAmount: number;
  readonly dueAmount: number;
}

@Pipe({ name: 'salePaymentKey', standalone: true })
export class SalePaymentKeyPipe implements PipeTransform {
  transform({ paymentMethod, paidAmount, dueAmount }: SalePayment): string {
    if (dueAmount > 0 && paidAmount === 0) return 'sales.newSale.paymentMethods.credit';

    const key = paymentMethodLabelKey(paymentMethod);
    // Older partial sales recorded as Credit have no evidence of how the paid part was collected.
    if (dueAmount > 0 && paidAmount > 0 && key !== 'shops.unknown' && key !== 'sales.newSale.paymentMethods.credit') {
      return key + 'Credit';
    }
    return key;
  }
}
