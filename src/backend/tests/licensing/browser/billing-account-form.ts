import type { Page } from '@playwright/test';

/** The creation form is folded under "create another" once the person has a billing account. */
export async function fillAccountName(page: Page, name: string): Promise<void> {
  await page.getByTestId('billing-account-form').waitFor({ state: 'attached' });
  const folded = page.locator('details:not([open])').filter({ has: page.getByTestId('billing-account-form') });
  if (await folded.count()) await folded.locator('summary').click();
  await page.getByTestId('billing-account-name').fill(name);
}
