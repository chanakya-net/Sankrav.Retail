import { expect, test, type Page, type Request } from '@playwright/test';

import { SUPPORTED_LANGUAGES } from '../../../src/app/core/i18n/language.constants';
import {
  APPROVED_PALETTES,
  expectAxeColorContrastClean,
  expectCloseRgb,
  expectContrastAtLeast,
  hexToCssRgb,
  hexToRgb,
  sampleElementColors,
  switchPaletteViaSiblingTab,
  type ApprovedPaletteSpec,
} from '../fixtures/palette-audit.helper';
import { mockAccount, mockLongTranslation } from '../fixtures/auth.fixture';
import { createShellScenario, installShellRoutes } from '../fixtures/shell.fixture';
import { mockExternalRequests } from '../support/audit-page';
import { AUDIT_VIEWPORTS } from '../support/layout-assertions';
import {
  assertActiveLocale,
  assertAuthLayout,
  auditPublicPage,
  isolatedLocalePage,
} from './public-pages.helpers';

const AUTH_ROUTES = ['/login', '/join', '/app-sign-in', '/app-return/ios', '/auth/logout-callback'] as const;
function viewportFor(projectName: string) {
  return projectName.includes('mobile') ? AUDIT_VIEWPORTS[0] : AUDIT_VIEWPORTS[1];
}

test('opens the invited shop only after ordinary sign-in for an existing member of another shop', async ({ page }) => {
  const scenario = createShellScenario({ role: 'Staff' });
  const session = { ...scenario.session, activeShopId: scenario.shops[1].shopId };
  await mockExternalRequests(page);
  await installShellRoutes(page, { ...scenario, session });
  let completions = 0;
  await mockAccount(page, async () => {
    expect(await page.evaluate(() => localStorage.getItem('inventory.auth.session.local'))).toBeNull();
    if (++completions === 1) return { outcome: 'joined', userId: session.user.id, shopId: session.activeShopId };
    return { outcome: 'signed-in', session };
  });
  await page.goto('/join#private-handoff');
  await expect(page.locator('.app-shell')).toBeVisible({ timeout: 20_000 });
  await expect(page.locator('.active-shop-caption').first()).toContainText('Secondary');
  expect(completions).toBe(2);
});

test('an accepted invitation starts a new sign-in before checking the verified email', async ({ page }) => {
  const joined = { userId: '30000000-0000-4000-8000-000000000001', shopId: '20000000-0000-4000-8000-000000000001' };
  const calls: Request[] = [];
  let completions = 0;
  page.on('request', request => {
    const path = new URL(request.url()).pathname;
    if (path.startsWith('/api/identity/') && request.method() === 'POST') calls.push(request);
  });
  await mockAccount(page, async () => ++completions === 1 ? { outcome: 'joined', ...joined } : { outcome: 'email-needed' });
  await page.goto('/join#private-handoff');
  await expect(page.getByRole('alert')).toContainText('Add and verify an email address', { timeout: 20_000 });
  expect(calls.map(call => new URL(call.url()).pathname)).toEqual([
    '/api/identity/invitation', '/api/identity/complete', '/api/identity/start', '/api/identity/complete',
  ]);
  const ordinary = calls[3];
  expect(await ordinary.headerValue('x-retail-joined-user')).toBe(joined.userId);
  expect(await ordinary.headerValue('x-retail-joined-shop')).toBe(joined.shopId);
  expect(await ordinary.headerValue('x-retail-entry')).toBeNull();
  expect(ordinary.postData()).not.toContain('private-handoff');
  expect(await page.evaluate(() => localStorage.getItem('inventory.auth.session.local'))).toBeNull();
});

test('invitation verification guides staff back to the invitation', async ({ page }) => {
  await mockAccount(page, async () => ({ outcome: 'second-factor-needed' }));
  await page.goto('/join#private-handoff');
  await expect(page.getByRole('alert')).toContainText('You need two-step verification to join this shop.');
  await expect(page.getByText('Open your invitation again to retry.')).toBeVisible();
  await expect(page.getByRole('link', { name: 'Manage Sankrav Account' })).toHaveAttribute('href', /\/Account\/Security$/);
  await expect(page.getByRole('button', { name: 'Continue with Sankrav Account' })).toHaveCount(0);
});

test('a denied invitation is scrubbed and cannot create a Retail session', async ({ page }) => {
  await mockAccount(page, async () => ({ outcome: 'access-denied' }));
  await page.goto('/join#private-handoff');
  await page.waitForURL(/\/login(?:\?|$)/);
  await expect(page.getByRole('alert')).toContainText('Access denied', { timeout: 15_000 });
  expect(page.url()).not.toContain('private-handoff');
  expect(await page.evaluate(() => localStorage.getItem('inventory.auth.session.local'))).toBeNull();
});

// eslint-disable-next-line max-lines-per-function -- Keep the suite title, hooks and project filters scoped to these tests.
test.describe('public-pages: locales and wildcard', () => {
  test('uses isolated locale setup, selected language, and long translations', async ({ page }, info) => {
    // Each locale opens four separate authentication pages and a fallback page.
    test.setTimeout(300_000);
    const viewport = viewportFor(info.project.name);
    for (const language of SUPPORTED_LANGUAGES) {
      for (const route of AUTH_ROUTES) {
        const localizedPage = await isolatedLocalePage(page.context(), language);
        try {
          await auditPublicPage(localizedPage, route, undefined, async (current) => {
            await assertActiveLocale(current, language);
            await assertAuthLayout(current, viewport);
          });
        } finally {
          await localizedPage.close();
        }
      }

      const wildcardPage = await isolatedLocalePage(page.context(), language);
      try {
        await auditPublicPage(wildcardPage, '/this-route-does-not-exist', undefined, async (current) => {
          await expect(current.locator('h1')).not.toHaveText('notFound.title');
          const width = await current.evaluate(() => document.documentElement.scrollWidth);
          expect(width).toBeLessThanOrEqual(viewport.width + 1);
        });
      } finally {
        await wildcardPage.close();
      }
    }

    const longLabelPage = await isolatedLocalePage(page.context(), 'hi-IN');
    try {
      await auditPublicPage(longLabelPage, '/login', async (current) => {
        await mockLongTranslation(current, 'hi-IN');
      }, async (current) => {
        await expect(current.locator('.ib-auth-body button')).toHaveText(/Sign in to continue managing every detail/);
        await assertAuthLayout(current, viewport);
      });
    } finally {
      await longLabelPage.close();
    }
  });

  test('renders wildcard route without failures or overflow', async ({ page }, info) => {
    await auditPublicPage(page, '/this-route-does-not-exist', undefined, async (current) => {
      await expect(current.getByText('Page Not Found')).toBeVisible();
      await expect(current.getByRole('link', { name: 'Go Back' })).toBeVisible();
      const width = await current.evaluate(() => document.documentElement.scrollWidth);
      expect(width).toBeLessThanOrEqual(viewportFor(info.project.name).width + 1);
    });
  });

  test('themes all public auth and invitation pages, focus, validation, and desktop visual panel @palette-public', async ({
    page,
  }, info) => {
    const isMobile = info.project.name.includes('mobile');
    const targetSpec = isMobile ? APPROVED_PALETTES[3] : APPROVED_PALETTES[1];
    const targetMode = isMobile ? 'dark' : 'light';

    await auditPublicPage(page, '/login', undefined, async (current) => {
      await assertLoginDefaultAndSwitchedPalette(current, targetSpec, targetMode, isMobile);
    });

    const otherPublicRoutes = AUTH_ROUTES.slice(1);
    for (const route of otherPublicRoutes) {
      await auditPublicPage(
        page,
        route,
        async (current) => {
          await seedPublicTheme(current, targetSpec.id, targetMode);
        },
        async (current) => {
          await assertPublicRoutePalette(current, targetSpec, targetMode, isMobile);
        },
      );
    }
  });

  test('themes login action and shell with WCAG AA contrast in lagoon light @palette-public', async ({
    page,
  }, info) => {
    const isMobile = info.project.name.includes('mobile');
    const lagoon = APPROVED_PALETTES[3];
    await auditPublicPage(
      page,
      '/login',
      async (current) => {
        await seedPublicTheme(current, lagoon.id, 'light');
      },
      async (current) => {
        await assertPublicRoutePalette(current, lagoon, 'light', isMobile);
        const footer = current.locator('.ib-auth-body button');
        await expect(footer).toBeVisible();
        await expectContrastAtLeast(footer, 4.5, 'lagoon light login action');
        await expectAxeColorContrastClean(current, '.ib-auth-shell');
      },
    );
  });

  test('wildcard route picks up stored palette and updates live while open @palette-public', async ({
    page,
  }) => {
    const initial = APPROVED_PALETTES[1];
    const next = APPROVED_PALETTES[3];
    await auditPublicPage(
      page,
      '/this-route-does-not-exist',
      async (current) => {
        await seedPublicTheme(current, initial.id, 'dark');
      },
      async (current) => {
        const shell = current.locator('.not-found-shell');
        const card = current.locator('.not-found-card');
        await expect(card).toBeVisible();
        await expect(current.locator('html')).toHaveAttribute('data-palette', initial.id);
        await expect(current.locator('html')).toHaveAttribute('data-theme', 'dark');
        await expect(shell).toHaveCSS('background-color', hexToCssRgb(initial.dark.canvas));
        await expect(card).toHaveCSS('background-color', hexToCssRgb(initial.dark.surface));

        await switchPaletteViaSiblingTab(current, next.id);
        await expect(current.locator('html')).toHaveAttribute('data-theme', 'dark');
        await expect(shell).toHaveCSS('background-color', hexToCssRgb(next.dark.canvas));
        await expect(card).toHaveCSS('background-color', hexToCssRgb(next.dark.surface));
        await expectContrastAtLeast(card.locator('.not-found-card__title'), 4.5, 'wildcard title');
        await expectAxeColorContrastClean(current, '.not-found-shell');
      },
    );
  });
});

async function seedPublicTheme(
  page: Page,
  paletteId: ApprovedPaletteSpec['id'],
  mode: 'light' | 'dark',
): Promise<void> {
  await page.addInitScript(
    ([palette, theme]) => {
      localStorage.setItem('sankrav-retail.merchant.palette.v1', palette);
      localStorage.setItem('sankrav-retail.theme.v1', theme);
    },
    [paletteId, mode] as const,
  );
}

async function assertLoginDefaultAndSwitchedPalette(
  page: Page,
  spec: ApprovedPaletteSpec,
  mode: 'light' | 'dark',
  isMobile: boolean,
): Promise<void> {
  if (!isMobile) {
    const visual = page.locator('.ib-auth-visual');
    await expect(visual).toHaveCSS('background-color', 'rgb(20, 23, 29)');
    await expect(visual.locator('.ib-auth-visual__eyebrow')).toHaveCSS('color', 'rgb(244, 162, 130)');
  }

  const trigger = page.locator('.ib-auth-topbar__controls').getByRole('button', { name: 'Appearance' });
  await trigger.click();
  const dialog = page.getByRole('dialog', { name: 'Appearance' });
  await expect(dialog).toBeVisible();
  const modeButton = dialog.getByRole('group', { name: 'Theme' }).getByRole('button', {
    name: mode === 'dark' ? 'Dark' : 'Light',
  });
  await modeButton.click();

  const paletteGroup = dialog.getByRole('group', { name: 'Palette' });
  await expect(paletteGroup).toBeVisible();
  const swatch = paletteGroup.getByRole('button', { name: spec.name, exact: true });
  await swatch.click();
  await expect(swatch).toHaveAttribute('aria-pressed', 'true');
  await expect(dialog.locator('.ib-theme-field__value')).toHaveText(spec.name);
  await expectContrastAtLeast(dialog.locator('.ib-theme-field__value'), 4.5, 'public palette active label');
  await page.keyboard.press('Escape');
  await expect(dialog).toHaveCount(0);
  await page.mouse.move(0, 0);

  await assertPublicRoutePalette(page, spec, mode, isMobile);

  const langSelect = page.locator('.ib-lang-pick select');
  await langSelect.focus();
  await expect(langSelect).toBeFocused();
  expectCloseRgb(
    (await sampleElementColors(page.locator('.ib-lang-pick'))).borderColor,
    hexToRgb(spec[mode].primary),
    'language select focus border',
  );

  const submitButton = page.locator('.ib-auth-body button');
  await expect(submitButton).toHaveCSS('background-color', hexToCssRgb(spec[mode].primary));
  await expect(submitButton).toHaveCSS('color', hexToCssRgb(spec[mode].primaryFg));
  await expectContrastAtLeast(submitButton, 4.5, 'login primary submit');
  await submitButton.focus();
  await expect(submitButton).toBeFocused();
  const footer = page.locator('.ib-auth-footer');
  if (await footer.count()) {
    await expectContrastAtLeast(footer, 4.5, `${spec.id} ${mode} auth footer`);
  }
  await expectAxeColorContrastClean(page, '.ib-auth-shell');
}

async function assertPublicRoutePalette(
  page: Page,
  spec: ApprovedPaletteSpec,
  mode: 'light' | 'dark',
  isMobile: boolean,
): Promise<void> {
  await expect(page.locator('html')).toHaveAttribute('data-palette', spec.id);
  await expect(page.locator('html')).toHaveAttribute('data-theme', mode);
  await expect(page.locator('.ib-auth-shell')).toHaveCSS('background-color', hexToCssRgb(spec[mode].canvas));
  await expect(page.locator('.ib-auth-card')).toHaveCSS('background-color', hexToCssRgb(spec[mode].surface));
  if (!isMobile) {
    const visual = page.locator('.ib-auth-visual');
    if (await visual.count()) {
      await expect(visual).toHaveCSS('background-color', hexToCssRgb(spec[mode].rail));
      await expect(visual.locator('.ib-auth-visual__title')).toHaveCSS('color', hexToCssRgb(spec[mode].ink));
      await expectContrastAtLeast(visual.locator('.ib-auth-visual__eyebrow'), 4.5, 'non-default auth visual eyebrow');
      await expectContrastAtLeast(visual.locator('.ib-auth-visual__meta'), 4.5, 'non-default auth visual meta');
    }
  }
  const footer = page.locator('.ib-auth-footer');
  if (await footer.count()) {
    await expectContrastAtLeast(footer, 4.5, `${spec.id} ${mode} auth footer`);
  }
  await expectAxeColorContrastClean(page, '.ib-auth-shell');
}
