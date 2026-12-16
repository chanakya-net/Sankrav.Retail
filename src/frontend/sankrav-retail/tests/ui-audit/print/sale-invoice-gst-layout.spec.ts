import { expect, test, type Page } from '@playwright/test';

import type {
  GstCreditNoteDocumentDto,
  SaleDto,
} from '../../../src/app/features/sales/services/sale.models';
import {
  defaultShopInvoiceFormat,
  type NormalInvoiceTemplate,
} from '../../../src/app/features/shops/services/shop-invoice-format.models';
import {
  NORMAL_SALE,
  createSaleInvoiceScenario,
  installSaleInvoiceFixture,
} from '../fixtures/sale-invoices.fixture';
import { installShellFixture } from '../fixtures/shell.fixture';
import {
  assertNoUnexpectedBrowserFailures,
  collectBrowserFailures,
  waitForStablePage,
} from '../support/audit-page';
import { assertA4Output, assertNoClippingOrOverlap } from './invoice-output.helpers';

const API_BASE = 'http://localhost:5277/api';

// Printable content widths at 96 dpi: A4 (210mm - 2×12mm = 186mm ≈ 703px), A5 landscape (210mm - 2×8mm = 194mm ≈ 733px).
const A4_PRINTABLE_WIDTH_PX = 703;
const A5_LANDSCAPE_PRINTABLE_WIDTH_PX = 733;

const TEMPLATE_CASES: readonly {
  readonly template: NormalInvoiceTemplate;
  readonly expectedClass: string;
  readonly printableWidthPx: number;
  readonly isA4Pdf: boolean;
}[] = [
  {
    template: 'ClassicA4',
    expectedClass: 'invoice--classic',
    printableWidthPx: A4_PRINTABLE_WIDTH_PX,
    isA4Pdf: true,
  },
  {
    template: 'ModernA4',
    expectedClass: 'invoice--modern',
    printableWidthPx: A4_PRINTABLE_WIDTH_PX,
    isA4Pdf: true,
  },
  {
    template: 'CompactA5',
    expectedClass: 'invoice--compact',
    printableWidthPx: A5_LANDSCAPE_PRINTABLE_WIDTH_PX,
    isA4Pdf: false,
  },
];

const GST_TAX_INVOICE_SALE: SaleDto = {
  ...NORMAL_SALE,
  saleId: 'sale-gst-tax-invoice',
  invoiceNumber: 'A/2627/000405',
  customerId: null,
  customerName: null,
  customerPhone: null,
  paymentMethod: 1,
  paidAmount: 100063,
  dueAmount: 0,
  totalBeforeDiscount: 100063,
  totalDiscountAmount: 5000,
  totalAmount: 100063,
  totalTaxAmount: 15257.24,
  document: {
    version: 2,
    documentType: 'TaxInvoice',
    issuedAt: '2026-12-16T11:30:00Z',
    businessDate: '2026-12-16',
    fiscalYearStart: 2026,
    seriesCode: 'A',
    number: 'A/2627/000405',
    seller: {
      legalName: 'Test Local Shop560078',
      tradeName: 'Test Local Shop560078',
      address: 'somewhere, somewher, Karnataka 560078',
      gstin: '29AATFN5393A1ZU',
      taxRegime: 'Regular',
      stateCode: '29',
      stateName: 'Karnataka',
    },
    buyer: {
      name: null,
      address: null,
      phone: null,
      gstin: null,
      stateCode: null,
      stateName: null,
    },
    placeOfSupplyStateCode: '29',
    placeOfSupplyStateName: 'Karnataka',
    isInterstate: false,
    reverseCharge: false,
    lines: [
      {
        lineNumber: 1,
        description: 'Aashirvaad Shudh Chakki Atta 1 kg',
        hsnOrSac: '110100',
        uom: 'PAC',
        quantity: 1,
        unitPrice: 63,
        discountAmount: 0,
        taxableValue: 60,
        taxRatePercent: 5,
        isExempt: false,
        taxComponents: [
          { kind: 'Cgst', ratePercent: 2.5, taxableBase: 60, amount: 1.5 },
          { kind: 'Sgst', ratePercent: 2.5, taxableBase: 60, amount: 1.5 },
        ],
        lineTotal: 63,
      },
      {
        lineNumber: 2,
        description: 'Commercial Cold Storage Display Unit',
        hsnOrSac: '84185000',
        uom: 'NOS',
        quantity: 10,
        unitPrice: 10500,
        discountAmount: 5000,
        taxableValue: 84745.76,
        taxRatePercent: 18,
        isExempt: false,
        taxComponents: [
          { kind: 'Cgst', ratePercent: 9, taxableBase: 84745.76, amount: 7627.12 },
          { kind: 'Sgst', ratePercent: 9, taxableBase: 84745.76, amount: 7627.12 },
        ],
        lineTotal: 100000,
      },
    ],
    totals: {
      taxableValue: 84805.76,
      exemptValue: 0,
      components: [
        { kind: 'Cgst', ratePercent: 2.5, taxableBase: 60, amount: 1.5 },
        { kind: 'Sgst', ratePercent: 2.5, taxableBase: 60, amount: 1.5 },
        { kind: 'Cgst', ratePercent: 9, taxableBase: 84745.76, amount: 7627.12 },
        { kind: 'Sgst', ratePercent: 9, taxableBase: 84745.76, amount: 7627.12 },
      ],
      totalTax: 15257.24,
      roundingAdjustment: 0,
      invoiceTotal: 100063,
    },
    declarations: [],
    signatureMode: 'AuthorisedSignatory',
    taxCalculation: 'component-split/1',
  },
  isLegacyDocument: false,
};

const GST_CREDIT_NOTE_DTO: GstCreditNoteDocumentDto = {
  saleReturnId: 'return-gst-1',
  returnNumber: 'RET-20261216-0001',
  status: 'Issued',
  voidedAt: null,
  voidReason: null,
  document: {
    version: 1,
    nature: 'CreditNote',
    issuedAt: '2026-12-16T12:00:00Z',
    businessDate: '2026-12-16',
    fiscalYearStart: 2026,
    seriesCode: 'CN',
    number: 'CN/2627/000012',
    seller: {
      legalName: 'Test Local Shop560078',
      tradeName: 'Test Local Shop560078',
      address: 'somewhere, somewher, Karnataka 560078',
      stateCode: '29',
      stateName: 'Karnataka',
      gstin: '29AATFN5393A1ZU',
      taxRegime: 'Regular',
    },
    buyer: {
      name: 'Bharat Retail Stores',
      phone: '+919811111111',
      address: '5 Market Lane, Bengaluru',
      gstin: '29AAGCB7383J1Z8',
      stateCode: '29',
      stateName: 'Karnataka',
    },
    placeOfSupplyStateCode: '29',
    placeOfSupplyStateName: 'Karnataka',
    isInterstate: false,
    reverseCharge: false,
    original: {
      number: 'A/2627/000405',
      businessDate: '2026-12-16',
      documentType: 'TaxInvoice',
      fiscalYearStart: 2026,
      invoiceTotal: 100063,
    },
    reason: 'SalesReturn',
    lines: [
      {
        lineNumber: 1,
        originalLineNumber: 2,
        saleItemId: 'sale-item-2',
        description: 'Commercial Cold Storage Display Unit',
        hsnOrSac: '84185000',
        uom: 'NOS',
        quantity: 2,
        taxableValue: 16949.15,
        taxRatePercent: 18,
        supplyClass: 'Taxable',
        taxComponents: [
          { kind: 'Cgst', ratePercent: 9, taxableBase: 16949.15, amount: 1525.42 },
          { kind: 'Sgst', ratePercent: 9, taxableBase: 16949.15, amount: 1525.42 },
        ],
        lineTotal: 20000,
      },
    ],
    totals: {
      taxableValue: 16949.15,
      exemptValue: 0,
      components: [
        { kind: 'Cgst', ratePercent: 9, taxableBase: 16949.15, amount: 1525.42 },
        { kind: 'Sgst', ratePercent: 9, taxableBase: 16949.15, amount: 1525.42 },
      ],
      totalTax: 3050.84,
      noteValue: 20000,
    },
    taxCalculation: 'component-split/1',
  },
};

function scenarioWithTemplate(template: NormalInvoiceTemplate) {
  const base = createSaleInvoiceScenario({ sales: [GST_TAX_INVOICE_SALE] });
  const shopDetails = Object.fromEntries(
    Object.entries(base.shell.shopDetails).map(([shopId, details]) => [
      shopId,
      {
        ...details,
        invoiceFormat: {
          ...defaultShopInvoiceFormat(shopId),
          normalTemplate: template,
          template,
        },
      },
    ]),
  );
  return { ...base, shell: { ...base.shell, shopDetails } };
}

async function assertNarrowViewportsContained(page: Page): Promise<void> {
  await page.emulateMedia({ media: 'screen', colorScheme: 'light' });
  for (const width of [768, 360]) {
    await page.setViewportSize({ width, height: 800 });
    const bounds = await page.evaluate(() => {
      const article = document.querySelector<HTMLElement>('article.invoice');
      const scroll = document.querySelector<HTMLElement>('.invoice__items-scroll');
      if (!article || !scroll) {
        throw new Error('Missing invoice elements.');
      }
      const articleRect = article.getBoundingClientRect();
      const scrollRect = scroll.getBoundingClientRect();
      return {
        pageOverflow: document.documentElement.scrollWidth - window.innerWidth,
        scrollRightOverflow: scrollRect.right - articleRect.right,
      };
    });
    expect(bounds.pageOverflow, `page overflow at ${width}px`).toBeLessThanOrEqual(1);
    expect(bounds.scrollRightOverflow, `table container overflow at ${width}px`).toBeLessThanOrEqual(
      0.5,
    );
  }
}

async function assertPrintViewportBounds(page: Page, printableWidthPx: number): Promise<void> {
  await page.setViewportSize({ width: printableWidthPx, height: 1032 });
  await page.emulateMedia({ media: 'print', colorScheme: 'light' });
  const articleWidth = await page
    .locator('article.invoice')
    .evaluate((el) => el.getBoundingClientRect().width);
  expect(articleWidth).toBeLessThanOrEqual(printableWidthPx + 1);
  await assertNoClippingOrOverlap(page);
}

test.describe('sale-invoice-gst-layout', () => {
  test.skip(
    ({ viewport }) => (viewport?.width ?? 0) < 1000,
    'Explicitly exercises desktop, print, tablet, and phone viewports.',
  );

  for (const { template, expectedClass, printableWidthPx, isA4Pdf } of TEMPLATE_CASES) {
    test(`keeps 9-column GST items inside ${template} bounds on desktop, print, tablet, and phone`, async ({
      page,
    }) => {
      const collector = collectBrowserFailures(page);
      try {
        await installSaleInvoiceFixture(page, scenarioWithTemplate(template));
        await page.setViewportSize({ width: 1280, height: 900 });
        await page.goto(`/sales/${GST_TAX_INVOICE_SALE.saleId}/print`);
        await page.emulateMedia({ media: 'screen', colorScheme: 'light' });
        await waitForStablePage(page);

        await expect(page.locator('article.invoice')).toHaveClass(new RegExp(expectedClass));
        await expect(page.locator('.invoice__items-scroll > .invoice__items thead th')).toHaveCount(
          9,
        );
        await assertNoClippingOrOverlap(page);
        await assertPrintViewportBounds(page, printableWidthPx);

        if (isA4Pdf) {
          await assertA4Output(page, 1, {
            requiredFragments: [
              'A/2627/000405',
              'Aashirvaad Shudh Chakki Atta 1 kg',
              'Commercial Cold Storage Display Unit',
            ],
          });
        }

        await assertNarrowViewportsContained(page);
        assertNoUnexpectedBrowserFailures(collector.failures);
      } finally {
        collector.dispose();
      }
    });
  }

  test('keeps 7-column GST credit note items inside A4 bounds on desktop, print, tablet, and phone', async ({
    page,
  }) => {
    const collector = collectBrowserFailures(page);
    try {
      const scenario = createSaleInvoiceScenario();
      await installShellFixture(page, scenario.shell);
      await page.route(`${API_BASE}/sales/returns/*/credit-note`, (route) =>
        route.fulfill({
          status: 200,
          contentType: 'application/json',
          body: JSON.stringify(GST_CREDIT_NOTE_DTO),
        }),
      );

      await page.setViewportSize({ width: 1280, height: 900 });
      await page.goto(`/sales/returns/${GST_CREDIT_NOTE_DTO.saleReturnId}/credit-note/print`);
      await page.emulateMedia({ media: 'screen', colorScheme: 'light' });
      await waitForStablePage(page);

      await expect(page.locator('.invoice__items-scroll > .invoice__items thead th')).toHaveCount(
        7,
      );
      await assertNoClippingOrOverlap(page);
      await assertPrintViewportBounds(page, A4_PRINTABLE_WIDTH_PX);
      await assertNarrowViewportsContained(page);
      assertNoUnexpectedBrowserFailures(collector.failures);
    } finally {
      collector.dispose();
    }
  });
});
