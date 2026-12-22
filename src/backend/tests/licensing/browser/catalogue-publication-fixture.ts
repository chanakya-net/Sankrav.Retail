import { openConsolePage } from './console-pages';
import { installMerchantSession } from './merchant-session';
import { requiredValue } from './required-value';
import { openAndRead } from './captured-read';
import { openSection } from './workspace-sections';
import { expect, type Page } from '@playwright/test';
import { origin, otp, signIn, type Enrolled } from './admin-recovery-fixture';

const merchant = requiredValue(process.env['CATALOGUE_PUBLICATION_MERCHANT_WEB']);
export const name = 'Fixture Growth';

export async function enableCatalogue(page: Page, owner: Enrolled) {
  await page.goto(origin + '/catalogue');
  await expect(page.getByRole('alert')).toContainText('Only a Licensing Manager');
  expect((await page.request.get(origin + '/api/admin/plans')).status()).toBe(403);
  await page.goto(origin + '/');
  await openConsolePage(page, 'Admin Access');
  const users = await (await page.request.get(origin + '/api/admin/users')).json();
  const self = users.items.find((row: { email: string }) => row.email.toLowerCase() === owner.email.toLowerCase());
  await page.getByTestId('admin-row-' + self.id).click();
  await page.getByRole('checkbox', { name: 'Licensing Manager', exact: true }).check();
  await page.getByLabel('Reason', { exact: true }).selectOption('responsibilities-changed');
  await page.getByLabel('I confirm these access changes.').check();
  await page.getByRole('button', { name: 'Save administrator access' }).click();
  await expect.poll(async () => (await page.request.get(origin + '/api/admin/auth/session')).status()).toBe(401);
  const active = await signIn(page, owner);
  await openConsolePage(page, 'Catalogue');
  await openSection(page, 'Published History');
  await expect(page.getByRole('heading', { name: 'Published versions' })).toBeVisible();
  return active;
}

export async function signInMerchant(page: Page) {
  await installMerchantSession(page, merchant + '/login', requiredValue(process.env['CATALOGUE_PUBLICATION_MERCHANT_EMAIL']));
}

export async function openPlans(page: Page) {
  const response = await openAndRead(page, merchant + '/billing/plans', path => path === '/api/billing/plans');
  expect(response.status()).toBe(200);
  expect(response.headers()['cache-control']).toContain('no-store');
  return (await response.json()).items as unknown[];
}

export async function prepare(page: Page, action: 'trial policy' | 'plan') {
  await openSection(page, 'Publication & Retirement');
  await page.getByRole('button', { name: action === 'plan' ? 'Review selected plan draft' : 'Review trial policy draft' }).click();
  await page.getByLabel('Publication reason').fill('Local immutable catalogue verification');
  const prepared = page.waitForResponse(response => new URL(response.url()).pathname.endsWith('/publish-preview')
    && response.request().method() === 'POST');
  await page.getByRole('button', { name: 'Prepare ' + action + ' preview' }).click();
  const response = await prepared;
  expect(response.status(), response.ok() ? 'Prepared exact preview' : (await response.json()).code).toBe(200);
  const snapshot = page.getByTestId('publication-snapshot');
  await expect(snapshot).toContainText('Development fixture');
  await expect(page.getByRole('button', { name: 'Confirm publication' })).toBeDisabled();
  return snapshot;
}

export async function nextPublicationOtp(account: Enrolled): Promise<{ code: string; account: Enrolled }> {
  const step = Math.max(account.step + 1, Math.floor(Date.now() / 30_000));
  await expect.poll(() => Math.floor(Date.now() / 30_000) + 1, { timeout: 35_000 }).toBeGreaterThanOrEqual(step);
  return { code: otp(account.seed, step), account: { ...account, step } };
}

export async function confirm(page: Page, account: Enrolled): Promise<Enrolled> {
  const next = await nextPublicationOtp(account);
  await page.locator('#publication-otp').fill(next.code);
  await page.getByLabel('I approve publication of these exact terms.').check();
  await page.getByRole('button', { name: 'Confirm publication' }).click();
  await expect(page.getByText('Version published', { exact: true })).toBeVisible();
  return next.account;
}

export async function draftTrial(page: Page) {
  await openSection(page, 'Trial Policy');
  await page.getByLabel('Active member cap').fill('5');
  await page.getByLabel('Concurrent trial shop cap').fill('2');
  await page.getByLabel('Trial terms version').fill('trial-local-1');
  await page.getByRole('button', { name: 'Save trial policy draft' }).click();
  await expect(page.getByText('All trial facts are recorded.')).toBeVisible();
}

export async function draftPlan(page: Page) {
  await page.locator('adm-workspace-header').getByRole('button', { name: 'New plan draft' }).click();
  await page.getByLabel('Plan kind').selectOption('multi-shop');
  await page.getByLabel('Plan name').fill(name);
  await page.getByLabel('Monthly base price (₹)').fill('1499');
  await page.getByLabel('Annual base price (₹)').fill('14990');
  await page.getByLabel('Purchased shop slots').fill('3');
  await page.getByLabel('Members per shop').fill('5');
  await page.getByLabel('Extra shops').selectOption('yes');
  await page.getByLabel('Extra-shop monthly price (₹)').fill('399');
  await page.getByLabel('Extra-shop annual price (₹)').fill('3990');
  await page.getByLabel('Customer terms version').fill('customer-local-1');
  await page.getByLabel('Refund policy version').fill('refund-local-1');
  await page.getByRole('button', { name: 'Save draft', exact: true }).click();
  await expect(page.getByText('All required facts are recorded.')).toBeVisible();
}

export async function history(page: Page) {
  const response = await page.request.get(origin + '/api/admin/catalogue/history');
  expect(response.status()).toBe(200);
  return (await response.json()).items as {
    status: string;
    versionId: string;
    snapshotHash: string;
    snapshot: { plan?: { versionNumber: number } };
    retirement?: { reason: string; retiredAt: string }
  }[];
}
