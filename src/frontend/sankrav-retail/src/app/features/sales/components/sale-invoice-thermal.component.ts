import { SalePaymentKeyPipe } from './sale-payment-key.pipe';
import { LocaleInstantPipe } from '../../../shared/pipes/locale-instant.pipe';
import { LocaleBusinessDatePipe } from '../../../shared/pipes/locale-business-date.pipe';
import { LocaleMoneyPipe } from '../../../shared/pipes/locale-money.pipe';
import { SaleCancellationRecordComponent } from './sale-cancellation-record.component';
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
  Input,
  Renderer2,
  afterNextRender,
  inject,
} from '@angular/core';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';
import type {
  InvoiceDeclaration,
  InvoiceDocument,
  SaleDto,
  SaleItemDto,
} from '../services/sale.models';
import type {
  InvoiceLogoSize,
  ShopInvoiceFormatSettingsDto,
  ThermalPaperWidth,
} from '../../shops/services/shop-invoice-format.models';
import type { ShopDetails } from '../../shops/services/shop.service';
import {
  type TaxSummaryRow,
  declarationKey,
  isUnregisteredReceipt,
  discountIncludingTax,
  documentTitleKey,
  groupTaxComponents,
  hasDistinctTradeName,
  missingDocumentNoteKey,
  paymentStatusKey,
  redeemedCreditNoteCodes,
  requiresBuyerTaxDetails,
  requiresHsnDetails,
  requiresTaxBreakupSummary,
  visibleDeclarations,
} from './sale-invoice-document.util';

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
export class SaleInvoiceThermalComponent implements AfterViewInit, OnChanges, OnDestroy {
  private readonly transloco = inject(TranslocoService);
  private readonly elementRef = inject(ElementRef<HTMLElement>);
  private readonly renderer = inject(Renderer2);
  private readonly injector = inject(Injector);
  private readonly destroyRef = inject(DestroyRef);
  private pageSizeStyleElement: HTMLStyleElement | null = null;
  private readonly onBeforePrint = () => this.applyContentFittedPageSize();

  @Input() sale!: SaleDto;
  /** The live shop: used only for a sale without an issued document. An issued document carries its own seller. */
  @Input() shop!: ShopDetails;
  @Input() pendingSync = false;
  /** Saved document facts for a nonfiscal preview, without a posted sale. */
  @Input() sampleDocument: InvoiceDocument | null = null;
  @Input() formatSettings: ShopInvoiceFormatSettingsDto | null = null;
  @Input() logoUrl: string | null = null;

  get thermalWidthMm(): ThermalPaperWidth {
    if (this.formatSettings?.thermalTemplate === 'ThermalCompact58') {
      return 58;
    }
    return this.formatSettings?.thermalWidthMm === 58 ? 58 : THERMAL_PAGE_WIDTH_MM;
  }

  get isModernThermal(): boolean {
    return this.formatSettings?.thermalTemplate === 'ThermalModern80';
  }

  get effectiveLogoUrl(): string | null {
    if (!this.logoUrl) {
      return null;
    }
    if (this.formatSettings && (!this.formatSettings.hasLogo || !this.formatSettings.showLogo)) {
      return null;
    }
    return this.logoUrl;
  }

  get logoSize(): InvoiceLogoSize {
    return this.formatSettings?.logoSize ?? 'Medium';
  }

  get monochromeLogo(): boolean {
    return this.formatSettings?.thermalMonochromeLogo ?? true;
  }

  get showBuyerDetails(): boolean {
    return this.formatSettings?.showBuyerDetails ?? true;
  }

  get effectiveShowBuyerDetails(): boolean {
    const doc = this.document;
    return doc && requiresBuyerTaxDetails(doc) ? true : this.showBuyerDetails;
  }

  get showHsnSummary(): boolean {
    return this.formatSettings?.showHsnSummary ?? true;
  }

  get effectiveShowLineHsn(): boolean {
    const doc = this.document;
    return doc && requiresHsnDetails(doc) ? true : this.showHsnSummary;
  }

  get effectiveShowTaxSummary(): boolean {
    const doc = this.document;
    return doc && requiresTaxBreakupSummary(doc) ? true : this.showHsnSummary;
  }

  get showPaymentDetails(): boolean {
    return this.formatSettings?.showPaymentDetails ?? true;
  }

  get showSignatory(): boolean {
    return this.formatSettings?.showSignatory ?? true;
  }

  get shopTagline(): string | null {
    return this.formatSettings?.shopTagline ?? null;
  }

  get upiId(): string | null {
    return this.formatSettings?.upiId ?? null;
  }

  get footerNote(): string | null {
    return this.formatSettings?.footerNote ?? null;
  }

  ngOnChanges(): void {
    if (this.pageSizeStyleElement) {
      this.applyContentFittedPageSize();
    }
  }

  get document(): InvoiceDocument | null {
    return this.sampleDocument ?? this.sale?.document ?? null;
  }

  get showGstDetails(): boolean {
    const document = this.document;
    return document !== null && !isUnregisteredReceipt(document);
  }

  get legacyDiscountIncludingTax(): number {
    return discountIncludingTax(this.sale);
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

  getCreditNoteSettlementCodes(): string[] {
    return redeemedCreditNoteCodes(this.sale);
  }

  getCreditNoteSettlementLabelKey(): string {
    const codes = this.getCreditNoteSettlementCodes();

    if (codes.length === 0) {
      return 'sales.invoice.creditNoteSettlement';
    }

    return 'sales.invoice.creditNoteSettlementWithCodes';
  }

  get shopAddress(): string {
    return [this.shop.address, this.shop.city, this.shop.state, this.shop.pincode]
      .filter(Boolean)
      .join(', ');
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

  getPaymentStatusKey(): string {
    return paymentStatusKey(this.sale);
  }

  getPaymentStatus(): string {
    return this.transloco.translate(this.getPaymentStatusKey());
  }

  missingDocumentNoteKey(): string | null {
    return missingDocumentNoteKey(this.sale, this.pendingSync);
  }

  documentTitleKey(document: InvoiceDocument): string {
    return documentTitleKey(document);
  }

  hasDistinctTradeName(document: InvoiceDocument): boolean {
    return hasDistinctTradeName(document);
  }

  declarationKey(declaration: InvoiceDeclaration): string {
    return declarationKey(declaration);
  }

  visibleDeclarations(document: InvoiceDocument): readonly InvoiceDeclaration[] {
    return visibleDeclarations(document);
  }

  taxSummary(document: InvoiceDocument): TaxSummaryRow[] {
    return groupTaxComponents(document.totals.components);
  }

  hasGoods(): boolean {
    return this.sale.items.some((i) => i.lineType === 'Goods');
  }

  hasServices(): boolean {
    return this.sale.items.some((i) => i.lineType === 'Service');
  }

  isMixedBill(): boolean {
    return this.hasGoods() && this.hasServices();
  }

  getGoodsItems(): SaleItemDto[] {
    return this.sale.items.filter((i) => i.lineType === 'Goods');
  }

  getServiceItems(): SaleItemDto[] {
    return this.sale.items.filter((i) => i.lineType === 'Service');
  }
}
