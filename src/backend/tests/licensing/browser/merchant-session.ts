import type { Page } from '@playwright/test';
import { readFileSync } from 'node:fs';
import { requiredValue } from './required-value';

interface RetailSession {
  accessToken: string;
  refreshToken: string;
  user: { id: string; email: string };
  activeShopId: string | null;
}

function verifyActor(session: RetailSession, email: string): RetailSession {
  if (!session?.accessToken || !session.refreshToken || session.user?.email?.toLowerCase() !== email.toLowerCase()) {
    throw new Error('Missing or mismatched Retail fixture session');
  }
  return session;
}

/** Compose runs have no test middleware. Their private file holds only already-issued Retail sessions. */
export function localSession(email: string): RetailSession {
  const file = requiredValue(process.env['RETAIL_ACCOUNT_SESSIONS_FILE']);
  let sessions: Record<string, RetailSession>;
  try {
    sessions = JSON.parse(readFileSync(file, 'utf8'));
  } catch {
    throw new Error('Could not load local fixture sessions');
  }
  return verifyActor(sessions[email.toLowerCase()], email);
}

/** The test process owns this credential. No fixture key is delivered to browser scripts. */
async function issueSession(origin: string, email: string): Promise<RetailSession> {
  const key = process.env['RETAIL_BROWSER_FIXTURE_KEY'];
  if (!key) return localSession(email);
  const response = await fetch(origin + '/api/test-fixture/merchant-session', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', 'X-Retail-Fixture': key },
    body: JSON.stringify({ email }),
    redirect: 'error',
  });
  if (!response.ok) throw new Error('Failed to admit the synthetic merchant');
  return verifyActor(await response.json() as RetailSession, email);
}

export async function installMerchantSession(page: Page, loginUrl: string, email: string): Promise<RetailSession> {
  const url = new URL(loginUrl);
  if (!['localhost', '127.0.0.1'].includes(url.hostname) || url.pathname !== '/login' ||
      !['https:', 'http:'].includes(url.protocol)) {
    throw new Error('A local merchant web host is required');
  }
  const session = await issueSession(url.origin, email);
  // Seed on a same-origin static resource so a half-booted SPA cannot race session installation.
  await page.goto(url.origin + '/favicon-32x32.png');
  await page.evaluate(({ origin, session }) => {
    if (location.origin !== origin) throw new Error('Unexpected merchant host');
    localStorage.setItem('inventory.auth.session.local', JSON.stringify({ ...session, rememberMe: true }));
  }, { origin: url.origin, session });
  await page.goto(loginUrl);
  await page.locator('.app-shell').waitFor({ state: 'attached' });
  return session;
}
