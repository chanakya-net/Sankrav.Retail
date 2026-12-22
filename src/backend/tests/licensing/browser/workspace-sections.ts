import { expect, type Page } from '@playwright/test';

/** The catalogue and account workspaces show one section at a time; the others are not in the page until opened. */
export async function openSection(page: Page, name: string): Promise<void> {
  const tab = page.getByRole('tab', { name });
  await tab.click();
  await expect(tab).toHaveAttribute('aria-selected', 'true');
}
