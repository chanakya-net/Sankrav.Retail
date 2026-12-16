import { expect, test } from '@playwright/test';

import type { SaleDto } from '../../../src/app/features/sales/services/sale.models';
import {
  defaultShopInvoiceFormat,
  type InvoiceFormatTemplate,
} from '../../../src/app/features/shops/services/shop-invoice-format.models';
import {
  NORMAL_SALE,
  createSaleInvoiceScenario,
  installSaleInvoiceFixture,
} from '../fixtures/sale-invoices.fixture';
import {
  assertNoUnexpectedBrowserFailures,
  collectBrowserFailures,
  waitForStablePage,
} from '../support/audit-page';
import { assertNoClippingOrOverlap } from './invoice-output.helpers';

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

function scenarioWithTemplate(template: InvoiceFormatTemplate) {
  const base = createSaleInvoiceScenario({ sales: [GST_TAX_INVOICE_SALE] });
  const shopDetails = Object.fromEntries(
    Object.entries(base.shell.shopDetails).map(([shopId, details]) => [
      shopId,
      {
        ...details,
        invoiceFormat: {
          ...defaultShopInvoiceFormat(shopId),
          template,
        },
      },
    ]),
  );
  return { ...base, shell: { ...base.shell, shopDetails } };
}

test.describe('sale-invoice-gst-layout', () => {
  for (const template of ['ClassicA4', 'ModernA4', 'CompactA5'] as const) {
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

        await expect(page.locator('.invoice__items-scroll > .invoice__items thead th')).toHaveCount(
          9,
        );
        await assertNoClippingOrOverlap(page);

        await page.emulateMedia({ media: 'print', colorScheme: 'light' });
        await assertNoClippingOrOverlap(page);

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
          expect(
            bounds.scrollRightOverflow,
            `table container overflow at ${width}px`,
          ).toBeLessThanOrEqual(0.5);
        }

        assertNoUnexpectedBrowserFailures(collector.failures);
      } finally {
        collector.dispose();
      }
    });
  }
});
