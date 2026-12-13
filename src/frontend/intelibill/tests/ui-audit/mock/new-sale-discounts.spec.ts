import { expect, test, type Page } from '@playwright/test';

import {
  APPROVED_PALETTES,
  expectContrastAtLeast,
  hexToCssRgb,
  readRootTokenRgb,
  switchPaletteViaSiblingTab,
} from '../fixtures/palette-audit.helper';
import {
  SELLABLES,
  assertNoHorizontalOverflow,
  installPosScenario,
  openBatchPicker,
  openPos,
} from './new-sale-pos.fixture';

async function openDiscountPicker(page: Page, theme: 'light' | 'dark' = 'light'): Promise<void> {
  await installPosScenario(page, { theme });
  const regular = { ...SELLABLES[1], salesPrice: 100, taxRatePercent: 0 };
  const offer = { ...SELLABLES[2], salesPrice: 100, taxRatePercent: 0, configuredBatchRulePercentage: 20 };
  await page.route('**/api/sales/sellables?**', route => route.fulfill({ json: [regular, offer] }));
  await page.route('**/api/sales/preview', route => {
    const { items } = route.request().postDataJSON();
    const lines = items.map((item: { quantity: number }) => ({
      ...item,
      configuredBatchRulePercentage: 20,
      maxAllowedItemDiscountFlat: 40 * item.quantity,
      maxAllowedItemDiscountPercent: 40,
      itemDiscountAmount: 20 * item.quantity,
      saleDiscountAmount: 0,
      preTaxAmountBeforeDiscount: 100 * item.quantity,
      lineTotalAmount: 80 * item.quantity,
      taxableAmount: 80 * item.quantity,
      taxAmount: 0,
    }));
    return route.fulfill({ json: {
      lines,
      totalTaxableAmount: lines[0].lineTotalAmount,
      totalAmount: lines[0].lineTotalAmount,
      totalDiscountAmount: lines[0].itemDiscountAmount,
      totalTaxAmount: 0,
      configuredSaleRule: null,
      saleLevelEligibleSubtotal: lines[0].lineTotalAmount,
      infos: [],
      warnings: [],
    } });
  });
  await openPos(page);
  await openBatchPicker(page);
  await expect(page.locator('.batch-offer')).toContainText(offer.batchNumber);
}

test('shows the selected batch offer first and confirms only previewed savings in the cart', async ({ page }) => {
  await openDiscountPicker(page);
  const banner = page.locator('.batch-offer');
  await expect(banner).toContainText('Save ₹20.00 each');
  await page.keyboard.press('ArrowDown');
  await expect(banner).toBeHidden();
  await page.keyboard.press('ArrowUp');
  await page.keyboard.press('Enter');
  await expect(page.locator('.cart-item-name ib-tag')).toHaveText('20% off');
  await expect(page.locator('.cart-savings')).toHaveText('₹20.00 saved');
  await page.locator('.qty-controls button').last().click();
  await expect(page.locator('.cart-savings')).toHaveText('₹40.00 saved');
  await expect(page.locator('.cart-line-total s')).toHaveText('₹200.00');
  await assertNoHorizontalOverflow(page);
});

test('Enter chooses Milk even when Milk Chocolate has a higher discount', async ({ page }) => {
  await installPosScenario(page);
  const milk = { ...SELLABLES[1], itemName: 'Milk' };
  const chocolate = { ...SELLABLES[2], itemName: 'Milk Chocolate', configuredBatchRulePercentage: 20 };
  await page.route('**/api/sales/sellables?**', route => route.fulfill({ json: [chocolate, milk] }));
  await openPos(page);
  await page.locator('app-batch-search-bar input').fill('milk');
  await page.getByRole('button', { name: 'Search' }).click();
  await expect(page.locator('.batch-option').first()).toBeFocused();
  await page.keyboard.press('Enter');
  await expect(page.locator('.cart-item-name')).toHaveText('Milk');
});

test('keeps confirmed amounts visible but blocks checkout until the edited quantity is priced', async ({ page }) => {
  await openDiscountPicker(page);
  await page.keyboard.press('Enter');
  const savings = page.locator('.cart-savings');
  const total = page.locator('.summary-total__amount');
  const submit = page.locator('.record-sale-btn');
  await expect(savings).toHaveText('₹20.00 saved');
  let release = () => {};
  const response = new Promise<void>(resolve => {
    release = resolve;
  });
  await page.route('**/api/sales/preview', async route => {
    await response;
    await route.fallback();
  }, { times: 1 });
  const request = page.waitForRequest('**/api/sales/preview');
  await page.locator('.qty-controls button').last().click();
  try {
    await expect(submit).toBeDisabled();
    await expect(page.locator('.new-sale-cart')).toContainText('Updating');
    await request;
    await expect(page.locator('.cart-item-name ib-tag')).toHaveText('20% off');
    await expect(savings).toHaveText('₹20.00 saved');
    await expect(page.locator('.cart-line-total')).toContainText('₹80.00');
    await expect(page.locator('.cart-total-value')).toHaveText('₹80.00');
    await expect(total).toHaveText('₹80.00');
    await expect(page.locator('.ib-currency-input input').first()).toHaveValue('80');
  } finally {
    release();
  }
  await expect(savings).toHaveText('₹40.00 saved');
  await expect(total).toHaveText('₹160.00');
  await expect(submit).toBeEnabled();
  await expect(page.locator('.new-sale-cart')).not.toContainText('Updating');

  await page.route('**/api/sales/preview', route => route.fulfill({ status: 400, json: {} }));
  await page.locator('.advanced-toggle button').click();
  await page.locator('.discount-type-select').selectOption({ index: 1 });
  const value = page.locator('.discount-editor input').first();
  await value.fill('5');
  await value.press('Tab');
  await page.locator('.advanced-toggle button').click();
  await expect(page.locator('.cart-item-name ib-tag')).toHaveText('Instant: 5%');
  await expect(savings).toBeHidden();
  await expect(submit).toBeDisabled();
  await expect(page.locator('.new-sale-cart')).not.toContainText('Updating');
});

async function checkDiscountColors(page: Page, selectors: readonly string[], label: string): Promise<void> {
  const ink = await readRootTokenRgb(page, '--ib-primary-ink');
  for (const selector of selectors) {
    const element = page.locator(selector);
    await expect(element).toHaveCSS('color', ink);
    await expectContrastAtLeast(element, 4.5, `${label} ${selector}`);
  }
}

for (const mode of ['light', 'dark'] as const) {
  test(`discounts track live palette changes in the picker and cart @palette-matrix ${mode}`, async ({ page }) => {
    await openDiscountPicker(page, mode);
    await page.keyboard.press('Enter');
    await expect(page.locator('.cart-savings')).toHaveText('₹20.00 saved');
    await openBatchPicker(page);
    const selected = page.locator('.batch-option.selected');
    const tag = selected.locator('.batch-id-row ib-tag');
    await expect(tag).toHaveText('20% off');
    for (const palette of APPROVED_PALETTES) {
      const label = `${palette.id} ${mode}`;
      await switchPaletteViaSiblingTab(page, palette.id);
      await expect(page.locator('html')).toHaveAttribute('data-theme', mode);
      await expect(tag).toHaveCSS('background-color', hexToCssRgb(palette[mode].primary));
      await expect(tag).toHaveCSS('color', hexToCssRgb(palette[mode].primaryFg));
      await expectContrastAtLeast(tag, 4.5, `${label} selected offer`);
      await expectContrastAtLeast(selected.locator('.batch-option-amount s'), 4.5, `${label} original batch price`);
      await checkDiscountColors(page, [
        '.batch-offer ib-tag',
        '.batch-offer .ib-num',
        '.batch-option.selected .batch-option-amount',
        '.batch-picker-selected-summary .batch-option-amount',
        '.cart-item-name ib-tag',
        '.cart-savings',
        '.cart-line-total',
        '.summary-line--discount',
      ], label);
      await expectContrastAtLeast(page.locator('.cart-line-total s'), 4.5, `${label} original line total`);
    }
    await page.keyboard.press('Escape');
    await expect(page.locator('.cart-savings')).toHaveText('₹20.00 saved');
    await assertNoHorizontalOverflow(page);
  });
}
