import { SalePaymentKeyPipe } from '../sale-payment-key.pipe';
import { CommonModule } from '@angular/common';
import { ChangeDetectionStrategy, Component, Input, inject } from '@angular/core';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';

import {
  type SaleCreditNoteRedemptionDto,
  type SaleDto,
} from '../../services/sale.models';
import { discountIncludingTax, paymentStatusKey } from '../sale-invoice-document.util';

@Component({
  selector: 'app-sale-summary-panel',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CommonModule, SalePaymentKeyPipe, TranslocoPipe],
  templateUrl: './sale-summary-panel.component.html',
  styleUrl: './sale-summary-panel.component.scss',
})
export class SaleSummaryPanelComponent {
  private readonly transloco = inject(TranslocoService);

  @Input({ required: true }) sale!: SaleDto;
  @Input() currency = 'INR';

  subtotalAmount(): number {
    return this.sale.subtotalBeforeDiscount ?? (this.sale.totalBeforeDiscount - this.sale.totalTaxAmount);
  }

  hasDiscount(): boolean {
    return this.sale.totalDiscountAmount > 0;
  }

  discountIncludingTax(): number {
    return discountIncludingTax(this.sale);
  }

  hasCreditNoteSettlement(): boolean {
    return (this.sale.creditNoteAppliedAmount ?? 0) > 0;
  }

  creditNoteRedemptions(): readonly SaleCreditNoteRedemptionDto[] {
    return this.sale.creditNoteRedemptions ?? [];
  }

  paymentStatusLabel(): string {
    return this.transloco.translate(paymentStatusKey(this.sale));
  }

  customerName(): string {
    return this.sale.customerName || this.transloco.translate('sales.invoice.walkInCustomer');
  }

  customerPhone(): string {
    return this.sale.customerPhone || this.transloco.translate('sales.detail.notProvided');
  }
}
