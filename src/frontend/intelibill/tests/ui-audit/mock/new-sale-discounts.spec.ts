import { expect, test } from '@playwright/test';

import {
  SELLABLES,
  assertNoHorizontalOverflow,
  installPosScenario,
  openBatchPicker,
  openPos,
} from './new-sale-pos.fixture';

test('shows the selected batch offer first and confirms only previewed savings in the cart', async ({ page }) => {
  await installPosScenario(page);
  const regular = { ...SELLABLES[1], salesPrice: 100, taxRatePercent: 0 };
  const offer = { ...SELLABLES[2], salesPrice: 100, taxRatePercent: 0, configuredBatchRulePercentage: 20 };
  await page.route('**/api/sales/sellables?**', route => route.fulfill({ json: [regular, offer] }));
  await page.route('**/api/sales/preview', route => {
    const { items } = route.request().postDataJSON();
    const lines = items.map((item: { quantity: number }) => ({
      ...item,
      configuredBatchRulePercentage: 20,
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
  const banner = page.locator('.batch-offer');
  await expect(banner).toContainText(offer.batchNumber);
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
