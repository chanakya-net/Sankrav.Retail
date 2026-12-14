export type InvoiceFormatTemplate = 'ClassicA4' | 'ModernA4' | 'CompactA5' | 'ThermalPos';
export type NormalInvoiceTemplate = 'ClassicA4' | 'ModernA4' | 'CompactA5';
export type ThermalInvoiceTemplate = 'ThermalClassic80' | 'ThermalModern80' | 'ThermalCompact58';
export type InvoiceDefaultPrintMode = 'Normal' | 'Thermal';
export type InvoiceLogoSize = 'Small' | 'Medium' | 'Large';
export type InvoiceLogoAlignment = 'Left' | 'Center' | 'Right';
export type ThermalPaperWidth = 58 | 80;

export interface ShopInvoiceFormatSettingsDto {
  readonly shopId: string;
  readonly version: number;
  readonly template: InvoiceFormatTemplate;
  readonly normalTemplate: NormalInvoiceTemplate;
  readonly thermalTemplate: ThermalInvoiceTemplate;
  readonly defaultPrintMode: InvoiceDefaultPrintMode;
  readonly accentColor: string;
  readonly thermalWidthMm: ThermalPaperWidth;
  readonly showLogo: boolean;
  readonly logoSize: InvoiceLogoSize;
  readonly logoAlignment: InvoiceLogoAlignment;
  readonly thermalMonochromeLogo: boolean;
  readonly showHsnSummary: boolean;
  readonly showBuyerDetails: boolean;
  readonly showPaymentDetails: boolean;
  readonly showSignatory: boolean;
  readonly shopTagline: string | null;
  readonly upiId: string | null;
  readonly footerNote: string | null;
  readonly hasLogo: boolean;
  readonly logoUpdatedAt: string | null;
  readonly updatedAt: string | null;
}

export interface UpdateShopInvoiceFormatRequest {
  readonly template: InvoiceFormatTemplate;
  readonly normalTemplate: NormalInvoiceTemplate;
  readonly thermalTemplate: ThermalInvoiceTemplate;
  readonly defaultPrintMode: InvoiceDefaultPrintMode;
  readonly accentColor: string;
  readonly thermalWidthMm: ThermalPaperWidth;
  readonly showLogo: boolean;
  readonly logoSize: InvoiceLogoSize;
  readonly logoAlignment: InvoiceLogoAlignment;
  readonly thermalMonochromeLogo: boolean;
  readonly showHsnSummary: boolean;
  readonly showBuyerDetails: boolean;
  readonly showPaymentDetails: boolean;
  readonly showSignatory: boolean;
  readonly shopTagline: string | null;
  readonly upiId: string | null;
  readonly footerNote: string | null;
  readonly expectedVersion: number;
}

export interface NormalTemplateOption {
  readonly id: NormalInvoiceTemplate;
  readonly nameKey: string;
  readonly paperKey: string;
}

export interface ThermalTemplateOption {
  readonly id: ThermalInvoiceTemplate;
  readonly nameKey: string;
  readonly paperKey: string;
  readonly widthMm: ThermalPaperWidth;
}

export interface InvoiceAccentOption {
  readonly hex: string;
  readonly labelKey: string;
}

/** Maximum selectable raw logo file size before client-side resizing (10 MB). */
export const MAX_SHOP_LOGO_BYTES = 10 * 1024 * 1024;
/** Maximum resized upload size enforced by both the client resizer and the API (190 KB). */
export const MAX_SHOP_LOGO_UPLOAD_BYTES = 190 * 1024;
/** 3x print resolution for the largest displayed invoice logo (170x68 CSS px on A4/A5); matches server cap. */
export const SHOP_LOGO_MAX_WIDTH_PX = 512;
export const SHOP_LOGO_MAX_HEIGHT_PX = 256;
export const SHOP_LOGO_RESIZE_QUALITY = 0.85;
export const ALLOWED_SHOP_LOGO_MIME_TYPES: readonly string[] = [
  'image/png',
  'image/jpeg',
  'image/webp',
];

export const NORMAL_TEMPLATE_OPTIONS: readonly NormalTemplateOption[] = [
  {
    id: 'ClassicA4',
    nameKey: 'shops.invoiceFormat.templates.classicA4.name',
    paperKey: 'shops.invoiceFormat.templates.classicA4.paper',
  },
  {
    id: 'ModernA4',
    nameKey: 'shops.invoiceFormat.templates.modernA4.name',
    paperKey: 'shops.invoiceFormat.templates.modernA4.paper',
  },
  {
    id: 'CompactA5',
    nameKey: 'shops.invoiceFormat.templates.compactA5.name',
    paperKey: 'shops.invoiceFormat.templates.compactA5.paper',
  },
];

export const THERMAL_TEMPLATE_OPTIONS: readonly ThermalTemplateOption[] = [
  {
    id: 'ThermalClassic80',
    nameKey: 'shops.invoiceFormat.templates.thermalClassic80.name',
    paperKey: 'shops.invoiceFormat.templates.thermalClassic80.paper',
    widthMm: 80,
  },
  {
    id: 'ThermalModern80',
    nameKey: 'shops.invoiceFormat.templates.thermalModern80.name',
    paperKey: 'shops.invoiceFormat.templates.thermalModern80.paper',
    widthMm: 80,
  },
  {
    id: 'ThermalCompact58',
    nameKey: 'shops.invoiceFormat.templates.thermalCompact58.name',
    paperKey: 'shops.invoiceFormat.templates.thermalCompact58.paper',
    widthMm: 58,
  },
];

export const INVOICE_ACCENT_OPTIONS: readonly InvoiceAccentOption[] = [
  { hex: '#c2410c', labelKey: 'shops.invoiceFormat.accents.terracotta' },
  { hex: '#18181b', labelKey: 'shops.invoiceFormat.accents.slate' },
  { hex: '#047857', labelKey: 'shops.invoiceFormat.accents.forest' },
  { hex: '#1d4ed8', labelKey: 'shops.invoiceFormat.accents.indigo' },
];

export function defaultShopInvoiceFormat(shopId: string): ShopInvoiceFormatSettingsDto {
  return {
    shopId,
    version: 0,
    template: 'ClassicA4',
    normalTemplate: 'ClassicA4',
    thermalTemplate: 'ThermalClassic80',
    defaultPrintMode: 'Normal',
    accentColor: '#c2410c',
    thermalWidthMm: 80,
    showLogo: true,
    logoSize: 'Medium',
    logoAlignment: 'Left',
    thermalMonochromeLogo: true,
    showHsnSummary: true,
    showBuyerDetails: true,
    showPaymentDetails: true,
    showSignatory: true,
    shopTagline: null,
    upiId: null,
    footerNote: null,
    hasLogo: false,
    logoUpdatedAt: null,
    updatedAt: null,
  };
}

export function resolveThermalWidth(template: ThermalInvoiceTemplate | null | undefined): ThermalPaperWidth {
  return template === 'ThermalCompact58' ? 58 : 80;
}

export function isThermalDefaultFormat(settings: ShopInvoiceFormatSettingsDto | null | undefined): boolean {
  if (!settings) {
    return false;
  }
  return settings.defaultPrintMode === 'Thermal' || settings.template === 'ThermalPos';
}

export function toUpdateInvoiceFormatRequest(
  draft: ShopInvoiceFormatSettingsDto,
  expectedVersion: number,
): UpdateShopInvoiceFormatRequest {
  return {
    template: draft.defaultPrintMode === 'Thermal' ? 'ThermalPos' : draft.normalTemplate,
    normalTemplate: draft.normalTemplate,
    thermalTemplate: draft.thermalTemplate,
    defaultPrintMode: draft.defaultPrintMode,
    accentColor: draft.accentColor,
    thermalWidthMm: resolveThermalWidth(draft.thermalTemplate),
    showLogo: draft.showLogo,
    logoSize: draft.logoSize,
    logoAlignment: draft.logoAlignment,
    thermalMonochromeLogo: draft.thermalMonochromeLogo,
    showHsnSummary: draft.showHsnSummary,
    showBuyerDetails: draft.showBuyerDetails,
    showPaymentDetails: draft.showPaymentDetails,
    showSignatory: draft.showSignatory,
    shopTagline: draft.shopTagline,
    upiId: draft.upiId,
    footerNote: draft.footerNote,
    expectedVersion,
  };
}

export function serializeEditableInvoiceFormat(settings: ShopInvoiceFormatSettingsDto): string {
  return JSON.stringify([
    settings.normalTemplate,
    settings.thermalTemplate,
    settings.defaultPrintMode,
    settings.accentColor,
    settings.showLogo,
    settings.logoSize,
    settings.logoAlignment,
    settings.thermalMonochromeLogo,
    settings.showHsnSummary,
    settings.showBuyerDetails,
    settings.showPaymentDetails,
    settings.showSignatory,
    settings.shopTagline ?? '',
    settings.upiId ?? '',
    settings.footerNote ?? '',
  ]);
}
