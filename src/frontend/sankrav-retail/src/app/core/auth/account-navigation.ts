import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import type { AuthResult } from './auth.models';
import { type AccountAttempt, discardAttempt, protectAttempt, takeAttempt } from './account-attempt';
import { digest, encode } from './account-digest';
import { API_BASE_URL } from './auth.constants';
import { AuthService } from './auth.service';
import { hasCoverageShare } from './pending-coverage-share';
import { SignOutQueue } from './sign-out-queue';

const BASE = API_BASE_URL + '/identity/';
const RANDOM = /^[A-Za-z0-9_-]{43}$/;

interface Bootstrap {
  csrf: string;
  accountPortal: string;
}

type Mode = AccountAttempt['mode'];

export type Refusal = 'restart' | 'access-denied' | 'email-needed' | 'second-factor-needed' | 'unavailable';
type Result =
  | { outcome: Refusal; userId?: string }
  | { outcome: 'signed-in'; session: AuthResult }
  | { outcome: 'app-return'; returnUrl: string };

export function checkedNavigation(value: string, portal: string): URL {
  const url = new URL(value);
  if (url.protocol !== 'https:' || url.origin !== new URL(portal).origin || url.username || url.password) {
    throw new Error('Unexpected origin');
  }
  return url;
}

export function appLink(value: string): URL {
  const url = checkedNavigation(value, location.origin);
  if (!/^\/app-return\/(android|ios)$/.test(url.pathname) || url.search || !RANDOM.test(url.hash.slice(1))) {
    throw new Error('Invalid return link');
  }
  return url;
}

function validEntry(mode: Mode, value: string | null): boolean {
  if (mode === 'app') return RANDOM.test(value ?? '');
  return mode !== 'join' || /^[A-Za-z0-9_-]{1,1024}$/.test(value ?? '');
}

function requestsFirstShop(attempt: AccountAttempt): boolean {
  return attempt.mode === 'web' && !attempt.requireMfa && !hasCoverageShare();
}

@Injectable({ providedIn: 'root' })
export class AccountNavigation {
  private readonly auth = inject(AuthService);
  private readonly signOuts = inject(SignOutQueue);
  private readonly http = inject(HttpClient);

  signedOut(): boolean {
    return this.signOuts.signedOut();
  }

  async bootstrap(): Promise<Bootstrap> {
    const result = await firstValueFrom(this.http.get<Bootstrap>(BASE + 'bootstrap', { cache: 'no-store', redirect: 'error' }));
    checkedNavigation(result.accountPortal, result.accountPortal);
    return result;
  }

  async start(mode: Mode, entry: string | null, requireMfa = false, ownerKey?: string, firstShopUserId?: string): Promise<string> {
    const owner = mode === 'web' && requireMfa ? this.auth.sessionIdentity() ?? undefined : undefined;
    await this.discard();
    if (!validEntry(mode, entry)) {
      throw new Error('Invalid entry');
    }
    const fresh = await this.signOuts.beforeLogin();
    const { csrf, accountPortal } = await this.bootstrap();
    const binding = mode === 'app'
      ? await this.post<{ forceFresh: boolean; requireMfa: boolean }>('app/bind', { attempt: entry }, csrf)
      : null;
    const tabSecret = encode(crypto.getRandomValues(new Uint8Array(32)));
    const tabDigest = await digest(tabSecret);
    await protectAttempt({ tabSecret, mode, ownerKey, requireMfa, owner, firstShopUserId });
    try {
      const body = mode === 'join' ? { tabDigest, handoff: entry } : {
        tabDigest,
        returnPage: mode === 'app' ? '/app-return' : '/login',
        forceFresh: fresh || !!binding?.forceFresh,
        sharedDevice: false,
        requireMfa: requireMfa || !!binding?.requireMfa,
      };
      const route = mode === 'join' ? 'invitation' : 'start';
      const { navigationUrl } = await this.post<{ navigationUrl: string }>(route, body, csrf);
      return checkedNavigation(navigationUrl, accountPortal).href;
    } catch (error) {
      await this.discard();
      throw error;
    }
  }

  async complete(): Promise<{ result: Result; ownerKey?: string; firstShopUserId?: string }> {
    const value = await takeAttempt();
    if (!value) return { result: { outcome: 'restart' } };
    const { tabSecret, mode, ownerKey } = value;
    const { csrf } = await this.bootstrap();
    const entry = requestsFirstShop(value);
    const headers = entry ? { 'X-Retail-Entry': 'first-shop' } : undefined;
    const result = await this.post<Result>('complete', { tabSecret }, csrf, headers);
    if (entry && result.outcome === 'second-factor-needed' && result.userId) {
      this.signOuts.signedIn();
      return { result, firstShopUserId: result.userId };
    }
    if (mode === 'app' && result.outcome === 'signed-in') throw new Error('Unexpected session');
    if (mode !== 'app' && result.outcome === 'app-return') throw new Error('Unexpected link');
    if (result.outcome === 'signed-in') {
      if (mode === 'web' && value.requireMfa) {
        const refusal = await this.verifyOwner(value, result.session);
        if (refusal) return { result: { outcome: refusal } };
      }
      this.signOuts.signedIn();
    }
    return { result, ownerKey };
  }

  private async verifyOwner(attempt: AccountAttempt, session: AuthResult): Promise<Refusal | null> {
    const current = this.auth.sessionIdentity();
    const { owner, firstShopUserId } = attempt;
    const changed = firstShopUserId
      ? session.user.id !== firstShopUserId || this.signedOut() || (current && current.userId !== firstShopUserId)
      : owner && (current?.sessionId !== owner.sessionId ||
          current.userId !== owner.userId || session.user.id !== owner.userId);
    if (!changed && session.ownerVerified === true) return null;
    this.signOuts.enqueue(await digest(session.refreshToken), current?.sessionId ?? undefined);
    void this.signOuts.flush();
    return changed ? 'access-denied' : 'second-factor-needed';
  }

  discard(): Promise<void> {
    return discardAttempt();
  }

  private post<T>(path: string, body: object, csrf: string, headers?: Record<string, string>): Promise<T> {
    return firstValueFrom(this.http.post<T>(BASE + path, body, {
      headers: { 'X-CSRF': csrf, ...headers }, cache: 'no-store', redirect: 'error',
    }));
  }
}
