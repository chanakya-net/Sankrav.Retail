import type { Page } from '@playwright/test';

import { SHOP_ENDPOINTS } from '../../../src/app/core/auth/auth.constants';
import type {
  AuthResult,
  AuthUser,
} from '../../../src/app/core/auth/auth.models';
import type { SupportedLanguage } from '../../../src/app/core/i18n/language.constants';

const LANGUAGE_STORAGE_KEY = 'inventory.preferences.language';

export const MOCK_AUTH_USER: AuthUser = {
  id: 'ui-audit-user-001',
  email: 'ui-audit@example.com',
  phoneNumber: '+919800000000',
  firstName: 'Audit',
  lastName: 'User',
  language: 'en-IN',
};

export const MOCK_AUTH_RESULT: AuthResult = {
  accessToken: 'ui-audit-access-token',
  refreshToken: 'ui-audit-refresh-token',
  accessTokenExpiresAt: new Date(Date.now() + 60 * 60 * 1000).toISOString(),
  refreshTokenExpiresAt: new Date(Date.now() + 24 * 60 * 60 * 1000).toISOString(),
  user: MOCK_AUTH_USER,
  activeShopId: null,
  shops: [],
};

export interface MockEndpointOptions {
  readonly status: number;
  readonly body: unknown;
  readonly delayMs?: number;
}

async function mockEndpoint(page: Page, url: string, options: MockEndpointOptions): Promise<void> {
  await page.route(url, async (route) => {
    if (options.delayMs) {
      await new Promise((resolve) => setTimeout(resolve, options.delayMs));
    }

    await route.fulfill({
      status: options.status,
      contentType: 'application/json',
      body: JSON.stringify(options.body),
    });
  });
}

export async function mockAccount(
  page: Page,
  complete: () => Promise<unknown> = async () => ({ outcome: 'signed-in', session: MOCK_AUTH_RESULT }),
): Promise<void> {
  const accountPortal = 'https://account.example.test';
  await page.route('**/api/identity/bootstrap', (route) => route.fulfill({ json: { accountPortal, csrf: 'csrf' } }));
  await page.route('**/api/identity/{start,invitation}', async (route) => {
    const url = new URL(page.url());
    const request = route.request();
    if (request.headers()['x-csrf'] !== 'csrf' || request.headers()['authorization'] || url.hash) {
      throw new Error('The account request was not isolated');
    }
    const callback = new URL('/login?complete=1', url).href;
    await page.route(accountPortal + '/sign-in', (redirect) =>
      redirect.fulfill({ contentType: 'text/html', body: '<script>location.replace(' + JSON.stringify(callback) + ')</script>' }),
    );
    return route.fulfill({ json: { navigationUrl: accountPortal + '/sign-in' } });
  });
  await page.route('**/api/identity/complete', async (route) => route.fulfill({ json: await complete() }));
}

export function mockAuthenticatedShellRequests(page: Page): Promise<void> {
  return mockEndpoint(page, SHOP_ENDPOINTS.me, { status: 200, body: [] });
}

export async function setStoredLanguage(page: Page, language: SupportedLanguage): Promise<void> {
  await page.addInitScript(
    ([key, value]) => {
      window.localStorage.setItem(key, value);
    },
    [LANGUAGE_STORAGE_KEY, language] as const,
  );
}

export async function mockLongTranslation(page: Page, language: SupportedLanguage): Promise<string> {
  const longLabel =
    'Sign in to continue managing every detail of your inventory, suppliers, customers, sales, and reports.';

  await page.route(`**/assets/i18n/${language}.json`, async (route) => {
    const response = await route.fetch();
    const translation = await response.json() as { account?: Record<string, unknown> };

    await route.fulfill({
      response,
      json: { ...translation, account: { ...translation.account, continue: longLabel } },
    });
  });

  return longLabel;
}
