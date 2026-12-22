import { expect, type Page } from '@playwright/test';

/** The console has one language menu for every page. */
export async function chooseConsoleLanguage(page: Page, code: string): Promise<void> {
  await page.getByTestId('console-language').click();
  await page.locator('[data-lang="' + code + '"]').click();
  await expect(page.locator('html')).toHaveAttribute('lang', code);
}
