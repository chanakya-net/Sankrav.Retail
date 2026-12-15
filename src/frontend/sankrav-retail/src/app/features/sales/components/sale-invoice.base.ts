import { Directive, Input, Renderer2, inject } from '@angular/core';
import { TranslocoService } from '@jsverse/transloco';

import type {
  InvoiceLogoSize,
  ShopInvoiceFormatSettingsDto,
} from '../../shops/services/shop-invoice-format.models';
import type { ShopDetails } from '../../shops/services/shop.service';
import type {
  InvoiceDeclaration,
  InvoiceDocument,
  SaleDto,
  SaleItemDto,
} from '../services/sale.models';
import {
  declarationKey,
  discountIncludingTax,
  documentTitleKey,
  isUnregisteredReceipt,
  missingDocumentNoteKey,
  paymentStatusKey,
  redeemedCreditNoteCodes,
  requiresBuyerTaxDetails,
  visibleDeclarations,
} from './sale-invoice-document.util';

@Directive()
export abstract class SaleInvoiceBase {
  protected readonly transloco = inject(TranslocoService);
  protected readonly renderer = inject(Renderer2);
  protected pageSizeStyleElement: HTMLStyleElement | null = null;

  @Input() sale!: SaleDto;
  /** The live shop: used only for a sale without an issued document. An issued document carries its own seller. */
  @Input() shop!: ShopDetails;
  @Input() pendingSync = false;
  /** Saved document facts for a nonfiscal preview, without a posted sale. */
  @Input() sampleDocument: InvoiceDocument | null = null;
  @Input() formatSettings: ShopInvoiceFormatSettingsDto | null = null;
  @Input() logoUrl: string | null = null;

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

  get shopAddress(): string {
    return [this.shop.address, this.shop.city, this.shop.state, this.shop.pincode]
      .filter(Boolean)
      .join(', ');
  }

  getCreditNoteSettlementCodes(): string[] {
    return redeemedCreditNoteCodes(this.sale);
  }

  getCreditNoteSettlementLabelKey(): string {
    const codes = this.getCreditNoteSettlementCodes();
    return codes.length === 0
      ? 'sales.invoice.creditNoteSettlement'
      : 'sales.invoice.creditNoteSettlementWithCodes';
  }

  getPaymentStatusKey(): string {
    return paymentStatusKey(this.sale);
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
