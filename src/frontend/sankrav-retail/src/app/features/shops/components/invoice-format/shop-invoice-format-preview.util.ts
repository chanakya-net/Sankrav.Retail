import type {
  InvoiceDocument,
  InvoiceDocumentLine,
  InvoiceDocumentTotals,
} from '../../../sales/services/sale.models';
import { formatLocalIsoDate } from '../../../../shared/utils/date-time.util';
import type { ShopDetails } from '../../services/shop.service';

export interface PreviewShopIdentity {
  readonly name: string;
  readonly address?: string | null;
  readonly gstNumber?: string | null;
  readonly state?: string | null;
  readonly stateCode?: string | null;
}

export function buildPreviewInvoiceDocument(
  shop: ShopDetails | PreviewShopIdentity | null,
  fallbackShopName: string,
  sampleBuyerName: string,
  sampleItemNames: readonly [string, string],
): InvoiceDocument {
  const legalName = shop?.name?.trim() || fallbackShopName;
  const gstin = shop?.gstNumber?.trim() || null;
  const gstEnabled = gstin !== null;
  const stateName = shop?.state?.trim() || 'Karnataka';
  const stateCode = resolveStateCode(shop);
  const now = new Date();

  return {
    version: 3,
    documentType: gstEnabled ? 'TaxInvoice' : 'Receipt',
    issuedAt: now.toISOString(),
    businessDate: formatLocalIsoDate(now),
    fiscalYearStart: now.getMonth() >= 3 ? now.getFullYear() : now.getFullYear() - 1,
    seriesCode: 'A',
    number: '',
    seller: {
      legalName,
      tradeName: legalName,
      address: buildShopAddress(shop),
      gstin,
      stateCode,
      stateName,
      taxRegime: gstEnabled ? 'Regular' : 'Unregistered',
    },
    buyer: {
      name: sampleBuyerName,
      phone: '+91 98450 32118',
      address: '100 Feet Road, Indiranagar, Bengaluru',
      gstin: gstEnabled ? '29AADCA7412N1Z9' : null,
      stateCode,
      stateName,
    },
    placeOfSupplyStateCode: stateCode,
    placeOfSupplyStateName: stateName,
    isInterstate: false,
    reverseCharge: false,
    lines: buildPreviewLines(gstEnabled, sampleItemNames),
    totals: buildPreviewTotals(gstEnabled),
    declarations: [],
    signatureMode: 'AuthorisedSignatory',
    taxCalculation: 'component-split/1',
  };
}

function buildPreviewLines(
  gstEnabled: boolean,
  sampleItemNames: readonly [string, string],
): readonly InvoiceDocumentLine[] {
  const rate = gstEnabled ? 18 : 0;
  return [
    {
      lineNumber: 1,
      description: sampleItemNames[0],
      hsnOrSac: '8509',
      uom: 'Nos',
      quantity: 2,
      unitPrice: 1200,
      discountAmount: 0,
      taxableValue: 2400,
      taxRatePercent: rate,
      isExempt: !gstEnabled,
      taxComponents: gstEnabled
        ? [
            { kind: 'Cgst', ratePercent: 9, taxableBase: 2400, amount: 216 },
            { kind: 'Sgst', ratePercent: 9, taxableBase: 2400, amount: 216 },
          ]
        : [],
      lineTotal: gstEnabled ? 2832 : 2400,
    },
    {
      lineNumber: 2,
      description: sampleItemNames[1],
      hsnOrSac: '8516',
      uom: 'Nos',
      quantity: 1,
      unitPrice: 1500,
      discountAmount: 100,
      taxableValue: 1400,
      taxRatePercent: rate,
      isExempt: !gstEnabled,
      taxComponents: gstEnabled
        ? [
            { kind: 'Cgst', ratePercent: 9, taxableBase: 1400, amount: 126 },
            { kind: 'Sgst', ratePercent: 9, taxableBase: 1400, amount: 126 },
          ]
        : [],
      lineTotal: gstEnabled ? 1652 : 1400,
    },
  ];
}

function buildPreviewTotals(gstEnabled: boolean): InvoiceDocumentTotals {
  if (!gstEnabled) {
    return {
      taxableValue: 3800,
      exemptValue: 0,
      components: [],
      totalTax: 0,
      roundingAdjustment: 0,
      invoiceTotal: 3800,
    };
  }

  return {
    taxableValue: 3800,
    exemptValue: 0,
    components: [
      { kind: 'Cgst', ratePercent: 9, taxableBase: 3800, amount: 342 },
      { kind: 'Sgst', ratePercent: 9, taxableBase: 3800, amount: 342 },
    ],
    totalTax: 684,
    roundingAdjustment: 0,
    invoiceTotal: 4484,
  };
}

function resolveStateCode(shop: ShopDetails | PreviewShopIdentity | null): string {
  if (!shop) {
    return '29';
  }
  if ('taxProfile' in shop) {
    return shop.taxProfile?.stateCode || '29';
  }
  return ('stateCode' in shop ? shop.stateCode : null) || '29';
}

function buildShopAddress(shop: ShopDetails | PreviewShopIdentity | null): string {
  if (!shop) {
    return '';
  }
  if ('city' in shop) {
    return [shop.address, shop.city, shop.state, shop.pincode].filter(Boolean).join(', ');
  }
  return shop.address?.trim() || '';
}
