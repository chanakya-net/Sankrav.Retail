import { expect, test, type APIRequestContext, type Page } from '@playwright/test';
import { installMerchantSession } from './merchant-session';
import { readFile, writeFile } from 'node:fs/promises';

// A local Sankrav Account session supplied by the isolated stack is used before and after restart.
const phase = process.env['LICENSING_STACK_PHASE'] ?? 'enroll';
const merchant = required('LICENSING_STACK_MERCHANT_WEB');
const admin = required('LICENSING_STACK_ADMIN_WEB');
const actor = 'owner@licensing-stack.test';
const artifacts = required('LICENSING_STACK_ARTIFACTS');
const credentialsFile = `${artifacts}/.fixture-credentials.json`;
const stateFile = `${artifacts}/browser-state.json`;

function required(name: string): string {
  const value = process.env[name];
  if (!value) throw new Error(`${name} is required; run scripts/dev/test-licensing-stack.sh --case browser`);
  return value.replace(/\/$/, '');
}

async function apiSession(page: Page) {
  const auth = await installMerchantSession(page, merchant + '/login', actor);
  return { headers: { Authorization: 'Bearer ' + auth.accessToken }, userId: auth.user.id };
}

async function myShops(request: APIRequestContext, headers: Record<string, string>) {
  const response = await request.get(`${merchant}/api/shops/me`, { headers });
  expect(response.status()).toBe(200);
  return (await response.json()) as { shopId?: string; id?: string; shopName?: string; name?: string }[];
}

const shopIdOf = (shop: { shopId?: string; id?: string }) => shop.shopId ?? shop.id ?? '';

test('merchant web: Sankrav Account session and shop persistence on real PostgreSQL', async ({
  page,
  request,
}) => {
  if (phase === 'enroll') {
    const session = await apiSession(page);
    await page.screenshot({ path: artifacts + '/merchant-enrolled.png', fullPage: true });
    const created = await request.post(`${merchant}/api/shops`, {
      headers: session.headers,
      data: { name: 'LicensingStack Fixture Shop', address: '1 Test Road', city: 'Pune', state: 'Maharashtra', pincode: '411001' },
    });
    expect(created.status()).toBe(200);
    // Creating a shop changes the caller's authority, so the answer carries the new scoped token.
    const scope = (await created.json()) as { accessToken: string; activeShopId: string };
    const shops = await myShops(request, { Authorization: `Bearer ${scope.accessToken}` });
    expect(shops).toHaveLength(1);
    expect(shopIdOf(shops[0])).toBe(scope.activeShopId);
    // One tenant-scoped (row-level secured) record, so the harness can show the runtime role
    // sees it only under that shop's scope.
    const customer = await request.post(`${merchant}/api/customers`, {
      headers: { Authorization: `Bearer ${scope.accessToken}` },
      data: {
        name: 'LicensingStack Fixture Customer',
        phoneNumber: '9876543210',
        address: null,
        isActive: true,
        creditPolicyMode: 'NoCredit',
      },
    });
    expect([200, 201]).toContain(customer.status());
    await writeFile(credentialsFile, JSON.stringify({ email: actor }), { mode: 0o600 });
    await writeFile(stateFile, JSON.stringify({ userId: session.userId, shopId: shopIdOf(shops[0]) }, null, 1));
    return;
  }
  const state = JSON.parse(await readFile(stateFile, 'utf8')) as { userId: string; shopId: string };
  const session = await apiSession(page);
  await page.screenshot({ path: artifacts + '/merchant-signed-in-after-restart.png', fullPage: true });
  expect(session.userId).toBe(state.userId);
  const shops = await myShops(request, session.headers);
  expect(shops.map(shopIdOf)).toEqual([state.shopId]);
});

test('admin web: separate origin denies provider access to a signed-in merchant browser', async ({ page }) => {
  await apiSession(page);
  const merchantKeys = await page.evaluate(() => Object.keys(localStorage).length);
  expect(merchantKeys).toBeGreaterThan(0);

  const adminPaths: string[] = [];
  page.on('request', (request) => {
    if (request.url().startsWith(admin)) adminPaths.push(new URL(request.url()).pathname);
  });
  // This stack has no provider owner or signing root. An unavailable refresh
  // context leaves the session unconfirmed and the Console closed.
  const context = page.waitForResponse(response =>
    new URL(response.url()).pathname === '/api/admin/auth/sign-in/context');
  await page.goto(`${admin}/`);
  const unavailable = await context;
  expect(unavailable.status()).toBe(503);
  expect(unavailable.headers()['cache-control']).toBe('no-store');
  await expect(page).toHaveURL(`${admin}/`);
  await expect(page.getByRole('alert')).toContainText('We could not confirm your provider session.');
  await expect(page.getByRole('heading', { name: 'Granted capabilities' })).toHaveCount(0);
  await page.screenshot({ path: `${artifacts}/admin-denied-${phase}.png`, fullPage: true });

  await expect.poll(() => adminPaths.filter((path) => /^\/(api|hubs|ngsw)([/.-]|$)/.test(path))).toEqual([
    '/api/admin/auth/session',
    '/api/admin/auth/sign-in/context',
  ]);
  expect(await page.evaluate(() => Object.keys(localStorage).length)).toBe(0);
  expect(await page.evaluate(async () => (await navigator.serviceWorker.getRegistrations()).length)).toBe(0);
  const borrowed = await page.evaluate(async () => {
    const response = await fetch('/api/shops/me', { credentials: 'include' });
    return { status: response.status, cache: response.headers.get('cache-control') };
  });
  expect(borrowed).toEqual({ status: 404, cache: 'no-store' });
});
