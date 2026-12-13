import { requiredValue } from '../../helpers/required-value';
import {
  chromium,
  expect,
  firefox,
  test,
  webkit,
  type BrowserType,
  type Page,
} from '@playwright/test';

import { SUPPORTED_LANGUAGES } from '../../../src/app/core/i18n/language.constants';
import {
  assertNoUnexpectedBrowserFailures,
  collectBrowserFailures,
  waitForStablePage,
} from '../support/audit-page';
import {
  LONG_PURCHASE_ORDER,
  PURCHASE_ORDER_STATUSES,
  createPurchaseOrdersScenario,
  installPurchaseOrdersFixture,
  type PurchaseOrdersScenario,
} from '../fixtures/purchase-orders.fixture';

const ROUTE = '/inventory/purchase-orders';
const VIEWPORTS = [
  { width: 360, height: 800, summaryColumns: 2 },
  { width: 719, height: 900, summaryColumns: 2 },
  { width: 721, height: 900, summaryColumns: 2 },
  { width: 1099, height: 900, summaryColumns: 2 },
  { width: 1101, height: 900, summaryColumns: 4 },
  { width: 1440, height: 900, summaryColumns: 4 },
] as const;

const STATUS_CASES = [
  {
    order: requiredValue(PURCHASE_ORDER_STATUSES[0]),
    status: 'Draft',
    actions: [/edit/i, /place order/i, /delete/i],
  },
  { order: requiredValue(PURCHASE_ORDER_STATUSES[1]), status: 'Placed', actions: [/receive/i] },
  { order: requiredValue(PURCHASE_ORDER_STATUSES[2]), status: 'Partially', actions: [/receive/i, /close/i] },
  { order: requiredValue(PURCHASE_ORDER_STATUSES[3]), status: 'Received', actions: [] },
  { order: requiredValue(PURCHASE_ORDER_STATUSES[4]), status: 'Closed', actions: [] },
  { order: requiredValue(PURCHASE_ORDER_STATUSES[5]), status: 'Cancelled', actions: [] },
] as const;

// eslint-disable-next-line max-lines-per-function -- Keep the suite title, hooks and project filters scoped to these tests.
test.describe('purchase-order-detail', () => {
  for (const statusCase of STATUS_CASES) {
    test(`renders ${statusCase.status} status and permitted actions`, async ({ page }) => {
      await withDetailPage(
        page,
        createPurchaseOrdersScenario({ orders: [statusCase.order] }),
        async () => {
          await expect(page.locator('.po-hero')).toBeVisible();
          await expect(page.locator('.po-status-pill')).toContainText(statusCase.status);
          await expect(page.locator('.summary-card')).toHaveCount(4);
          await expect(page.locator('.po-detail-page table.ib-table').first()).toBeVisible();
          await assertActions(page, statusCase.actions);
        },
        statusCase.order.purchaseOrderId,
      );
    });
  }

  test('renders long lines and populated receipt history values', async ({ page }) => {
    const scenario = createPurchaseOrdersScenario({
      orders: [{ ...LONG_PURCHASE_ORDER, status: 'Received' }],
      withLongLines: true,
      withReceiptHistory: true,
    });
    await withDetailPage(
      page,
      scenario,
      async () => {
        const mainRows = page.locator('.po-detail-page > .directory-panel tbody tr');
        await expect(mainRows).toHaveCount(2);
        await expect(mainRows.first()).toContainText('Very Long Description');
        await expect(mainRows.first()).toContainText('100');
        await expect(mainRows.first()).toContainText('75');

        const history = page.locator('app-purchase-order-receipt-history');
        await expect(history).toBeVisible();
        await expect(history.locator('.receipt-block')).toHaveCount(2);
        await expect(history.locator('.receipt-number')).toHaveText([
          'REC-2026-001',
          'REC-2026-002',
        ]);
        await expect(history.locator('tbody tr')).toHaveCount(2);
        await expect(history).toContainText('BATCH-2026-001');
        await expect(history).toContainText('50');
        await expect(history).toContainText('25');
      },
      LONG_PURCHASE_ORDER.purchaseOrderId,
    );
  });

  test('renders loading and accessible error states', async ({ page }) => {
    await installPurchaseOrdersFixture(page, createPurchaseOrdersScenario({ apiState: 'loading' }));
    await page.goto(`${ROUTE}/${requiredValue(PURCHASE_ORDER_STATUSES[0]).purchaseOrderId}`);
    await expect(page.locator('app-page-skeleton')).toBeVisible();
    await expect(page.locator('app-page-skeleton [role="status"][aria-busy="true"]')).toBeVisible();
    await page.unrouteAll({ behavior: 'ignoreErrors' });

    await installPurchaseOrdersFixture(page, createPurchaseOrdersScenario({ apiState: 'error' }));
    await page.goto(`${ROUTE}/${requiredValue(PURCHASE_ORDER_STATUSES[0]).purchaseOrderId}`);
    await expect(page.getByRole('alert')).toBeVisible();
    await expect(page.locator('.po-hero')).toHaveCount(0);
  });

  test('edits a dense receipt with the keyboard and keeps all lots when filtering', async ({ page }) => {
    const order = requiredValue(PURCHASE_ORDER_STATUSES[1]);
    const scenario = createPurchaseOrdersScenario({ orders: [order], withDenseLines: true });
    await withDetailPage(page, scenario, async () => {
      await page.locator('.po-detail-actions').getByRole('button', { name: 'Receive' }).click();
      const dialog = page.getByRole('dialog');
      const rows = dialog.getByTestId('receipt-row');
      await expect(rows).toHaveCount(35);
      const labels = ['Units received', 'MRP/unit', 'Sale price/unit'];
      for (const label of labels) {
        await expect(dialog.locator('.column-names')).toContainText(label);
        await expect(rows.first().getByLabel(label, { exact: true })).toHaveCount(1);
      }
      const quantity = rows.locator('[formcontrolname="quantity"]');
      await quantity.first().fill('2');
      await quantity.first().press('Enter');
      await expect(quantity.nth(1)).toBeFocused();
      await expect(rows.first().locator('[formcontrolname="totalPurchaseCost"]')).toHaveValue('100');
      await rows.first().locator('.barcode-autocomplete input').fill('CHECK-001');
      await dialog.getByTestId('receive-line-search').fill('check-001');
      await expect(rows).toHaveCount(1);
      await rows.first().locator('.expand').click();
      await rows.first().getByRole('button', { name: 'Split into lots' }).click();
      await expect(rows).toHaveCount(36);
      await expect(quantity.first()).toHaveValue('1');
      await expect(quantity.nth(1)).toHaveValue('1');
      await expect(dialog.locator('.receipt-lines')).toBeVisible();
      expect(await dialog.locator('.receipt-lines').evaluate(el => el.scrollWidth <= el.clientWidth)).toBe(true);
    }, order.purchaseOrderId);
  });

  test('validates receipt quantity then submits a receive result', async ({ page }) => {
    const scenario = createPurchaseOrdersScenario({
      orders: [LONG_PURCHASE_ORDER],
      withLongLines: true,
      withReceiptHistory: true,
    });
    await withDetailPage(
      page,
      scenario,
      async () => {
        await page.getByRole('button', { name: /receive/i }).click();
        const dialog = page.getByRole('dialog');
        const row = dialog.getByTestId('receipt-row');
        const quantity = row.locator('input[formcontrolname="quantity"]').first();
        const review = dialog.getByRole('button', { name: 'Review receipt' });

        await expect(dialog).toBeVisible();
        await expect(row).toHaveCount(1);
        await quantity.fill('26');
        await quantity.press('Tab');
        await expect(dialog.getByRole('alert')).toHaveText(
          'Quantity cannot exceed remaining quantity.',
        );
        await expect(review).toBeDisabled();

        await quantity.fill('25');
        await quantity.press('Tab');
        await row.locator('.barcode-autocomplete input').fill('AUDIT-BARCODE-001');
        const mrp = row.locator('input[formcontrolname="mrp"]');
        if (!(await mrp.isVisible())) {
          await row.locator('.expand').click();
        }
        await mrp.fill('120');
        await row.locator('input[formcontrolname="salesPrice"]').fill('100');
        await dialog.getByRole('button', { name: /Reference.*Notes/ }).click();
        await dialog.locator('[formcontrolname="referenceNumber"]').fill('INV-13');
        await dialog.locator('[formcontrolname="notes"]').fill('Check seal');
        let resume!: () => void;
        const hold = new Promise<void>(resolve => {
          resume = resolve;
        });
        await page.route('**/api/expiry-policies**', async route => {
          await hold;
          await route.fallback();
        });
        const received = page.waitForResponse(
          (response) =>
            response.request().method() === 'POST' &&
            response.url().endsWith('/purchase-orders/po-long-values/receipts'),
        );
        await review.click();
        await expect(dialog.locator('.review p')).toHaveText(['Reference · INV-13', 'Notes · Check seal']);
        const submit = dialog.getByRole('button', { name: 'Receive', exact: true });
        const checking = page.waitForRequest('**/api/expiry-policies**');
        await submit.click();
        try {
          await checking;
          await expect(dialog.locator('.review')).toBeVisible();
          await expect(dialog.locator('.receive-form')).toBeHidden();
          await expect(submit).toHaveAttribute('aria-busy', 'true');
          await expect(dialog.getByRole('button', { name: 'Edit', exact: true })).toBeDisabled();
        } finally {
          resume();
        }
        await received;

        await expect(dialog).toHaveCount(0);
        await expect(page.locator('.po-status-pill')).toContainText('Received');
        const history = page.locator('app-purchase-order-receipt-history');
        await expect(history.locator('.receipt-number')).toHaveText([
          'REC-2026-001',
          'REC-2026-002',
          'REC-2026-003',
        ]);
        await expect(history.locator('.receipt-block').last()).toContainText('25');
      },
      LONG_PURCHASE_ORDER.purchaseOrderId,
    );
  });

  test('warns and requires confirmation before receiving when MRP or sale price is missing', async ({ page }) => {
    const scenario = createPurchaseOrdersScenario({
      orders: [LONG_PURCHASE_ORDER],
      withLongLines: true,
      withReceiptHistory: true,
    });
    await withDetailPage(
      page,
      scenario,
      async () => {
        await page.getByRole('button', { name: /receive/i }).click();
        const dialog = page.getByRole('dialog');
        const row = dialog.getByTestId('receipt-row');
        await row.locator('.barcode-autocomplete input').fill('AUDIT-BARCODE-001');
        await row.locator('.expand').click();
        await expect(row.locator('.lot-toggles .lot-toggle')).toHaveCount(2);

        const review = dialog.getByRole('button', { name: 'Review receipt' });
        await row.locator('input[formcontrolname="salesPrice"]').fill('50');
        await expect(row.locator('.row-errors')).toContainText('Sale price/unit cannot exceed MRP/unit.');
        await expect(review).toBeDisabled();
        await row.locator('input[formcontrolname="salesPrice"]').fill('0');
        await expect(row.locator('.row-errors')).toHaveCount(0);

        await review.click();
        await expect(dialog.getByTestId('missing-pricing-warning')).toContainText('sale price will show as 0');

        const submit = dialog.getByRole('button', { name: 'Receive', exact: true });
        await submit.click();
        const confirmDialog = page.getByRole('alertdialog');
        await expect(confirmDialog).toContainText('sale price will show as 0');
        await confirmDialog.getByRole('button', { name: 'Edit prices', exact: true }).click();
        await expect(confirmDialog).toHaveCount(0);
        await expect(dialog.locator('.receive-form')).toBeVisible();
        await expect(row.locator('input[formcontrolname="mrp"]')).toBeFocused();

        await review.click();
        await submit.click();
        const received = page.waitForResponse(
          (response) =>
            response.request().method() === 'POST' &&
            response.url().endsWith('/purchase-orders/po-long-values/receipts'),
        );
        await confirmDialog.getByRole('button', { name: 'Proceed anyway', exact: true }).click();
        await received;
        await expect(dialog).toHaveCount(0);
      },
      LONG_PURCHASE_ORDER.purchaseOrderId,
    );
  });

  // eslint-disable-next-line no-empty-pattern -- Playwright requires destructuring before the testInfo argument.
  test('keeps detail content responsive and localized across the matrix', async ({}, testInfo) => {
    test.skip(
      testInfo.project.name !== 'chromium-mobile',
      'scoped browser, viewport, and locale matrix',
    );
    test.setTimeout(180_000);

    const scenario = createPurchaseOrdersScenario({
      orders: [LONG_PURCHASE_ORDER],
      withLongLines: true,
    });
    for (const browserType of [chromium, firefox, webkit]) {
      for (const viewport of VIEWPORTS) {
        await withDetailBrowser(browserType, viewport, scenario, (page) =>
          assertResponsiveDetail(page, viewport),
        );
      }
    }
    for (const locale of SUPPORTED_LANGUAGES) {
      for (const viewport of [VIEWPORTS[0], requiredValue(VIEWPORTS.at(-1))]) {
        await withDetailBrowser(
          chromium,
          viewport,
          createPurchaseOrdersScenario({
            locale,
            orders: [LONG_PURCHASE_ORDER],
            withLongLines: true,
          }),
          async (page) => {
            await assertLocalizedDetail(page, locale);
            await assertResponsiveDetail(page, viewport);
          },
        );
      }
    }
  });
});

async function withDetailPage(
  page: Page,
  scenario: PurchaseOrdersScenario,
  assertion: () => Promise<void>,
  purchaseOrderId: string,
): Promise<void> {
  const collector = collectBrowserFailures(page);
  try {
    await installPurchaseOrdersFixture(page, scenario);
    await page.goto(`${ROUTE}/${purchaseOrderId}`);
    await waitForStablePage(page);
    await assertion();
    assertNoUnexpectedBrowserFailures(collector.failures);
  } finally {
    collector.dispose();
  }
}

async function assertActions(page: Page, visibleActions: readonly RegExp[]): Promise<void> {
  const detail = page.locator('.po-detail-page');
  for (const action of [/edit/i, /place order/i, /delete/i, /receive/i, /close/i]) {
    const button = detail.getByRole('button', { name: action });
    if (visibleActions.some((visible) => visible.source === action.source)) {
      await expect(button).toBeVisible();
    } else {
      await expect(button).toHaveCount(0);
    }
  }
}

async function withDetailBrowser(
  browserType: BrowserType,
  viewport: (typeof VIEWPORTS)[number],
  scenario: PurchaseOrdersScenario,
  assertion: (page: Page) => Promise<void>,
): Promise<void> {
  const browser = await browserType.launch();
  const context = await browser.newContext({
    viewport,
    locale: scenario.shell.locale,
    timezoneId: 'Asia/Kolkata',
    colorScheme: 'light',
    reducedMotion: 'reduce',
    serviceWorkers: 'block',
    baseURL: 'http://127.0.0.1:4300',
  });
  const page = await context.newPage();

  try {
    await withDetailPage(
      page,
      scenario,
      () => assertion(page),
      LONG_PURCHASE_ORDER.purchaseOrderId,
    );
  } finally {
    await context.close();
    await browser.close();
  }
}

async function assertResponsiveDetail(
  page: Page,
  viewport: (typeof VIEWPORTS)[number],
): Promise<void> {
  await expect(page.locator('.po-detail-page .summary-grid')).toBeVisible();
  const metrics = await page.evaluate(() => {
    const lines = document.querySelector<HTMLElement>('.po-detail-page app-purchase-order-detail-lines .ib-table-wrap');
    const table = lines?.querySelector<HTMLElement>('.ib-table-viewport[role="region"][tabindex="0"]');
    const lineCells = Array.from(
      document.querySelectorAll<HTMLElement>('.po-detail-page app-purchase-order-detail-lines tbody tr td:first-child'),
    );
    const cards = Array.from(document.querySelectorAll<HTMLElement>('.summary-card'));
    const grid = document.querySelector<HTMLElement>('.summary-grid');
    const lineBounds = table?.getBoundingClientRect();
    // Long translated rows can exceed the kit's vertical viewport. Verify they remain reachable.
    const contentBottom = lineBounds && table ? lineBounds.top + table.scrollHeight : 0;
    return {
      documentWidth: document.documentElement.scrollWidth,
      summaryColumns: grid ? getComputedStyle(grid).gridTemplateColumns.split(' ').length : 0,
      cardsInsideViewport: cards.every((card) => {
        const bounds = card.getBoundingClientRect();
        return bounds.left >= 0 && bounds.right <= window.innerWidth;
      }),
      linesContainRows:
        !!lineBounds && lineCells.length > 0 &&
        lineCells.every((cell) => {
          const bounds = cell.getBoundingClientRect();
          return bounds.top >= lineBounds.top && bounds.bottom <= contentBottom + 1;
        }),
      lineTableAccessible: !!lines && !!table,
    };
  });

  expect(metrics.documentWidth).toBeLessThanOrEqual(viewport.width);
  expect(metrics.summaryColumns).toBe(viewport.summaryColumns);
  expect(metrics.cardsInsideViewport).toBe(true);
  expect(metrics.linesContainRows).toBe(true);
  expect(metrics.lineTableAccessible).toBe(true);
}

async function assertLocalizedDetail(
  page: Page,
  locale: (typeof SUPPORTED_LANGUAGES)[number],
): Promise<void> {
  const labels = await page.evaluate(async (activeLocale) => {
    const response = await fetch(`/assets/i18n/${activeLocale}.json`);
    const translations = (await response.json()) as {
      purchaseOrders: { detail: { title: string; lines: string }; actions: { receive: string } };
    };
    return translations.purchaseOrders;
  }, locale);

  await expect(page.locator('.po-detail-page .ib-panel__title').first()).toContainText(labels.detail.title);
  await expect(page.locator('.line-toggle')).toContainText(labels.detail.lines);
  await expect(page.getByRole('button', { name: labels.actions.receive })).toBeVisible();
}
