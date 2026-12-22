import { expect, type Locator, type Page } from '@playwright/test';

/** The palette lists every page the operator's grants allow, whichever menu group or tab holds it. */
async function searchPages(page: Page, name: string): Promise<{ palette: Locator; entry: Locator }> {
  await page.getByRole('button', { name: 'Command palette', exact: true }).click();
  const palette = page.getByRole('dialog', { name: 'Command palette' });
  await palette.getByRole('combobox').fill(name);
  return { palette, entry: palette.getByRole('option', { name }) };
}

export async function openConsolePage(page: Page, name: string): Promise<void> {
  const { palette, entry } = await searchPages(page, name);
  await entry.first().click();
  await expect(palette).toHaveCount(0);
}

export async function expectConsolePage(page: Page, name: string, granted = true): Promise<void> {
  const { palette, entry } = await searchPages(page, name);
  if (granted) await expect(entry.first()).toBeVisible();
  else await expect(entry).toHaveCount(0);
  await page.keyboard.press('Escape');
  await expect(palette).toHaveCount(0);
}
