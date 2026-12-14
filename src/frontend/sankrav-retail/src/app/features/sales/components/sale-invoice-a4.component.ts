import { SalePaymentKeyPipe } from './sale-payment-key.pipe';
import { LocaleInstantPipe } from '../../../shared/pipes/locale-instant.pipe';
import { LocaleMoneyPipe } from '../../../shared/pipes/locale-money.pipe';
import { GstDocumentPartiesComponent } from './gst-document-parties.component';
import { GstDocumentTaxSummaryComponent } from './gst-document-tax-summary.component';
import { SaleCancellationRecordComponent } from './sale-cancellation-record.component';
import { CommonModule } from '@angular/common';
import {
  type AfterViewInit,
  type OnChanges,
  type OnDestroy,
  ChangeDetectionStrategy,
  Component,
  Input,
  Renderer2,
  inject,
} from '@angular/core';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';
import {
  SALE_RETURN_CONDITIONS,
  type InvoiceDeclaration,
  type InvoiceDocument,
  type InvoiceDocumentLine,
  type SaleDto,
  type SaleItemDto,
} from '../services/sale.models';
import type {
  InvoiceFormatTemplate,
  InvoiceLogoAlignment,
  InvoiceLogoSize,
  ShopInvoiceFormatSettingsDto,
} from '../../shops/services/shop-invoice-format.models';
import type { ShopDetails } from '../../shops/services/shop.service';
import {
  declarationKey,
  isUnregisteredReceipt,
  discountIncludingTax,
  documentTitleKey,
  lineTaxAmount,
  missingDocumentNoteKey,
  paymentStatusKey,
  redeemedCreditNoteCodes,
  requiresBuyerTaxDetails,
  requiresTaxBreakupSummary,
  visibleDeclarations,
} from './sale-invoice-document.util';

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
export class SaleInvoiceA4Component implements AfterViewInit, OnChanges, OnDestroy {
  private readonly transloco = inject(TranslocoService);
  private readonly renderer = inject(Renderer2);
  private pageSizeStyleElement: HTMLStyleElement | null = null;

  @Input() sale!: SaleDto;
  /** The live shop: used only for a sale without an issued document. An issued document carries its own seller. */
  @Input() shop!: ShopDetails;
  @Input() pendingSync = false;
  /** Saved document facts for a nonfiscal preview, without a posted sale. */
  @Input() sampleDocument: InvoiceDocument | null = null;
  @Input() formatSettings: ShopInvoiceFormatSettingsDto | null = null;
  @Input() logoUrl: string | null = null;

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

  get logoAlignment(): InvoiceLogoAlignment {
    return this.formatSettings?.logoAlignment ?? 'Left';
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

  get effectiveShowHsnSummary(): boolean {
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

  getPaymentStatusKey(): string {
    return paymentStatusKey(this.sale);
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

  get shopAddress(): string {
    return [this.shop.address, this.shop.city, this.shop.state, this.shop.pincode]
      .filter(Boolean)
      .join(', ');
  }

  missingDocumentNoteKey(): string | null {
    return missingDocumentNoteKey(this.sale, this.pendingSync);
  }

  documentTitleKey(document: InvoiceDocument): string {
    return documentTitleKey(document);
  }

  declarationKey(declaration: InvoiceDeclaration): string {
    return declarationKey(declaration);
  }

  visibleDeclarations(document: InvoiceDocument): readonly InvoiceDeclaration[] {
    return visibleDeclarations(document);
  }

  lineTaxAmount(line: InvoiceDocumentLine): number {
    return lineTaxAmount(line);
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
