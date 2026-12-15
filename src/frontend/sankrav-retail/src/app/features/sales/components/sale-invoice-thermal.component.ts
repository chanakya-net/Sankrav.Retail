import { CommonModule } from '@angular/common';
import {
  type AfterViewInit,
  type OnChanges,
  type OnDestroy,
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  Injector,
  afterNextRender,
  inject,
} from '@angular/core';
import { TranslocoPipe } from '@jsverse/transloco';

import { LocaleBusinessDatePipe } from '../../../shared/pipes/locale-business-date.pipe';
import { LocaleInstantPipe } from '../../../shared/pipes/locale-instant.pipe';
import { LocaleMoneyPipe } from '../../../shared/pipes/locale-money.pipe';
import type { ThermalPaperWidth } from '../../shops/services/shop-invoice-format.models';
import type { InvoiceDocument, SaleItemDto } from '../services/sale.models';
import { SaleCancellationRecordComponent } from './sale-cancellation-record.component';
import {
  type TaxSummaryRow,
  groupTaxComponents,
  hasDistinctTradeName,
  requiresHsnDetails,
  requiresTaxBreakupSummary,
} from './sale-invoice-document.util';
import { SaleInvoiceBase } from './sale-invoice.base';
import { SalePaymentKeyPipe } from './sale-payment-key.pipe';

const THERMAL_PAGE_WIDTH_MM = 80;
// Guards against degenerate zero/tiny page heights if measured before layout settles.
const THERMAL_MIN_SINGLE_PAGE_HEIGHT_MM = 40;
// A receipt shorter than this fits on one content-sized page with no blank
// tail. Longer content falls back to this height per page so Chromium keeps
// pagination behavior for long receipts instead of forcing one giant page.
const THERMAL_MAX_SINGLE_PAGE_HEIGHT_MM = 297;
// Rounds up for sub-pixel layout and print-engine rounding.
const THERMAL_PAGE_HEIGHT_BUFFER_MM = 4;
const PX_TO_MM = 25.4 / 96;

@Component({
  selector: 'app-sale-invoice-thermal',
  standalone: true,
  imports: [
    LocaleMoneyPipe,
    LocaleBusinessDatePipe,
    LocaleInstantPipe,
    SaleCancellationRecordComponent,
    CommonModule,
    SalePaymentKeyPipe,
    TranslocoPipe,
  ],
  templateUrl: './sale-invoice-thermal.component.html',
  styleUrl: './sale-invoice-thermal.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SaleInvoiceThermalComponent
  extends SaleInvoiceBase
  implements AfterViewInit, OnChanges, OnDestroy
{
  private readonly elementRef = inject(ElementRef<HTMLElement>);
  private readonly injector = inject(Injector);
  private readonly destroyRef = inject(DestroyRef);
  private readonly onBeforePrint = () => this.applyContentFittedPageSize();

  get thermalWidthMm(): ThermalPaperWidth {
    if (this.formatSettings?.thermalTemplate === 'ThermalCompact58') {
      return 58;
    }
    return this.formatSettings?.thermalWidthMm === 58 ? 58 : THERMAL_PAGE_WIDTH_MM;
  }

  get isModernThermal(): boolean {
    return this.formatSettings?.thermalTemplate === 'ThermalModern80';
  }

  get monochromeLogo(): boolean {
    return this.formatSettings?.thermalMonochromeLogo ?? true;
  }

  get effectiveShowLineHsn(): boolean {
    const doc = this.document;
    return doc && requiresHsnDetails(doc) ? true : this.showHsnSummary;
  }

  get effectiveShowTaxSummary(): boolean {
    const doc = this.document;
    return doc && requiresTaxBreakupSummary(doc) ? true : this.showHsnSummary;
  }

  ngOnChanges(): void {
    if (this.pageSizeStyleElement) {
      this.applyContentFittedPageSize();
    }
  }

  ngAfterViewInit(): void {
    this.applyContentFittedPageSize();
    window.addEventListener('beforeprint', this.onBeforePrint);
    afterNextRender(
      () => {
        this.applyContentFittedPageSize();
        const fonts = (document as { fonts?: { ready?: Promise<unknown> } }).fonts;
        void fonts?.ready?.then(() => {
          if (!this.destroyRef.destroyed) {
            this.applyContentFittedPageSize();
          }
        });
      },
      { injector: this.injector },
    );
  }

  ngOnDestroy(): void {
    window.removeEventListener('beforeprint', this.onBeforePrint);
    this.pageSizeStyleElement?.remove();
    this.pageSizeStyleElement = null;
  }

  getCustomerDisplay(): string {
    if (this.sale.customerName) {
      return this.sale.customerName;
    }

    return this.transloco.translate('sales.history.walkIn');
  }

  getCustomerPhone(): string | null {
    return this.sale.customerPhone;
  }

  getLineDiscountAmount(item: SaleItemDto): number {
    return item.itemDiscountAmount + item.saleDiscountAmount;
  }

  getPaymentStatus(): string {
    return this.transloco.translate(this.getPaymentStatusKey());
  }

  hasDistinctTradeName(document: InvoiceDocument): boolean {
    return hasDistinctTradeName(document);
  }

  taxSummary(document: InvoiceDocument): TaxSummaryRow[] {
    return groupTaxComponents(document.totals.components);
  }

  private applyContentFittedPageSize(): void {
    const contentHeightPx = this.elementRef.nativeElement.scrollHeight;
    if (contentHeightPx <= 0) {
      return;
    }

    const contentHeightMm = contentHeightPx * PX_TO_MM;
    const pageHeightMm = Math.min(
      Math.max(
        Math.ceil(contentHeightMm) + THERMAL_PAGE_HEIGHT_BUFFER_MM,
        THERMAL_MIN_SINGLE_PAGE_HEIGHT_MM,
      ),
      THERMAL_MAX_SINGLE_PAGE_HEIGHT_MM,
    );

    if (!this.pageSizeStyleElement) {
      const style = this.renderer.createElement('style') as HTMLStyleElement;
      this.renderer.appendChild(document.head, style);
      this.pageSizeStyleElement = style;
    }
    this.pageSizeStyleElement.textContent =
      `@page { size: ${this.thermalWidthMm}mm ${pageHeightMm}mm; margin: 0; }`;
  }
}
