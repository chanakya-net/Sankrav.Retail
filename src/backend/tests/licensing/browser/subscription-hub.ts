import { expect, type Page } from '@playwright/test';

type HubStep = 'account' | 'permission' | 'plans' | 'status';

/** Subscription sits in a menu group that is folded until the person opens it or is on one of its pages. */
export async function openSubscriptionFromMenu(page: Page, label: string): Promise<void> {
  const menu = page.getByRole('navigation', { name: 'Main navigation' });
  const group = menu.getByRole('button', { name: 'Shop settings', exact: true });
  if (await group.getAttribute('aria-expanded') !== 'true') await group.click();
  await menu.getByRole('link', { name: label, exact: true }).click();
}

/** The hub opens on the first unfinished step, so a journey names the step it needs. */
export async function openHubStep(page: Page, step: HubStep): Promise<void> {
  const tab = page.getByTestId('hub-tab-' + step);
  await tab.click();
  await expect(tab).toHaveAttribute('aria-selected', 'true');
}

/** A created account moves the hub on to linking the active shop. Choosing a step before that would be undone. */
export async function continueFromCreatedAccount(page: Page, step: HubStep): Promise<void> {
  await expect(page.getByTestId('hub-tab-permission')).toHaveAttribute('aria-selected', 'true');
  await openHubStep(page, step);
}
