import { CommonModule } from '@angular/common';
import {
  type AfterViewInit,
  type OnChanges,
  type OnDestroy,
  ChangeDetectionStrategy,
  Component,
} from '@angular/core';
import { TranslocoPipe } from '@jsverse/transloco';

import { LocaleInstantPipe } from '../../../shared/pipes/locale-instant.pipe';
import { LocaleMoneyPipe } from '../../../shared/pipes/locale-money.pipe';
import type {
  InvoiceFormatTemplate,
  InvoiceLogoAlignment,
} from '../../shops/services/shop-invoice-format.models';
import { type InvoiceDocumentLine, SALE_RETURN_CONDITIONS } from '../services/sale.models';
import { GstDocumentPartiesComponent } from './gst-document-parties.component';
import { GstDocumentTaxSummaryComponent } from './gst-document-tax-summary.component';
import { SaleCancellationRecordComponent } from './sale-cancellation-record.component';
import { lineTaxAmount, requiresTaxBreakupSummary } from './sale-invoice-document.util';
import { SaleInvoiceBase } from './sale-invoice.base';
import { SalePaymentKeyPipe } from './sale-payment-key.pipe';

@Component({
  selector: 'app-sale-invoice-a4',
  standalone: true,
  imports: [
    LocaleMoneyPipe,
    LocaleInstantPipe,
    GstDocumentPartiesComponent,
    GstDocumentTaxSummaryComponent,
    SaleCancellationRecordComponent,
    CommonModule,
    SalePaymentKeyPipe,
    TranslocoPipe,
  ],
  templateUrl: './sale-invoice-a4.component.html',
  styleUrl: './sale-invoice-a4.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SaleInvoiceA4Component
  extends SaleInvoiceBase
  implements AfterViewInit, OnChanges, OnDestroy
{
  ngAfterViewInit(): void {
    this.syncPageSizeRule();
  }

  ngOnChanges(): void {
    this.syncPageSizeRule();
  }

  ngOnDestroy(): void {
    this.pageSizeStyleElement?.remove();
    this.pageSizeStyleElement = null;
  }

  get activeTemplate(): InvoiceFormatTemplate {
    const tpl = this.formatSettings?.template;
    if (tpl === 'ModernA4' || tpl === 'CompactA5') {
      return tpl;
    }
    return 'ClassicA4';
  }

  get accentColor(): string {
    return this.formatSettings?.accentColor ?? '#c2410c';
  }

  get logoAlignment(): InvoiceLogoAlignment {
    return this.formatSettings?.logoAlignment ?? 'Left';
  }

  get effectiveShowHsnSummary(): boolean {
    const doc = this.document;
    return doc && requiresTaxBreakupSummary(doc) ? true : this.showHsnSummary;
  }

  getReturnConditionLabel(condition: 1 | 2 | null): string {
    if (condition === null) {
      return this.transloco.translate('sales.returns.preview.refundOnlyService');
    }

    const condition_map = SALE_RETURN_CONDITIONS.find((c) => c.value === condition);
    return this.transloco.translate(condition_map?.labelKey ?? 'shops.unknown');
  }

  getCustomerDisplay(): string {
    if (this.sale.customerId) {
      return this.sale.customerName || this.transloco.translate('sales.invoice.customer');
    }
    return this.transloco.translate('sales.history.walkIn');
  }

  getCustomerPhone(): string | null {
    return this.sale.customerId ? this.sale.customerPhone : null;
  }

  lineTaxAmount(line: InvoiceDocumentLine): number {
    return lineTaxAmount(line);
  }

  private syncPageSizeRule(): void {
    if (this.activeTemplate !== 'CompactA5') {
      this.pageSizeStyleElement?.remove();
      this.pageSizeStyleElement = null;
      return;
    }

    if (!this.pageSizeStyleElement) {
      const style = this.renderer.createElement('style') as HTMLStyleElement;
      this.renderer.appendChild(document.head, style);
      this.pageSizeStyleElement = style;
    }
    this.pageSizeStyleElement.textContent = '@page { size: A5 landscape; margin: 8mm; }';
  }
}
