import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import type { AuthResult } from './auth.models';
import { type AccountAttempt, type JoinedShop, discardAttempt, protectAttempt, takeAttempt } from './account-attempt';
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
type Continuation = Pick<AccountAttempt, 'ownerKey' | 'firstShopUserId' | 'joined'>;

export type Refusal = 'restart' | 'access-denied' | 'email-needed' | 'second-factor-needed' | 'unavailable';
type Result =
  | { outcome: Refusal; userId?: string }
  | ({ outcome: 'joined' } & JoinedShop)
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

function completionHeaders(attempt: AccountAttempt): Record<string, string> {
  if (attempt.mode !== 'web') return {};
  if (attempt.joined) {
    return { 'X-Retail-Joined-User': attempt.joined.userId, 'X-Retail-Joined-Shop': attempt.joined.shopId };
  }
  return !attempt.requireMfa && !hasCoverageShare() ? { 'X-Retail-Entry': 'first-shop' } : {};
}

function assertExpectedResult(mode: Mode, result: Result): void {
  if (result.outcome === 'joined' && (mode !== 'join' || !result.userId || !result.shopId)) {
    throw new Error('Unexpected invitation');
  }
  if (mode !== 'web' && result.outcome === 'signed-in') throw new Error('Unexpected session');
  if (mode !== 'app' && result.outcome === 'app-return') throw new Error('Unexpected link');
}

function matchesMembership(joined: JoinedShop, session: AuthResult): boolean {
  return session.user.id === joined.userId
    && session.activeShopId === joined.shopId
    && session.shops.some(shop => shop.shopId === joined.shopId);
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

  private webContinuation(mode: Mode, requireMfa: boolean, continuation: Continuation) {
    if (mode !== 'web') return {};
    if (continuation.joined) return { joined: continuation.joined };
    if (!requireMfa) return {};
    const { ownerKey, firstShopUserId } = continuation;
    return { ownerKey, firstShopUserId, owner: this.auth.sessionIdentity() ?? undefined };
  }

  async start(mode: Mode, entry: string | null, requireMfa = false, continuation: Continuation = {}): Promise<string> {
    const binding = this.webContinuation(mode, requireMfa, continuation);
    await this.discard();
    if (!validEntry(mode, entry)) {
      throw new Error('Invalid entry');
    }
    const fresh = await this.signOuts.beforeLogin();
    const { csrf, accountPortal } = await this.bootstrap();
    const app = mode === 'app'
      ? await this.post<{ forceFresh: boolean; requireMfa: boolean }>('app/bind', { attempt: entry }, csrf)
      : null;
    const tabSecret = encode(crypto.getRandomValues(new Uint8Array(32)));
    const tabDigest = await digest(tabSecret);
    await protectAttempt({ tabSecret, mode, requireMfa, ...binding });
    try {
      const body = mode === 'join' ? { tabDigest, handoff: entry } : {
        tabDigest,
        returnPage: mode === 'app' ? '/app-return' : '/login',
        forceFresh: fresh || !!app?.forceFresh,
        sharedDevice: false,
        requireMfa: requireMfa || !!app?.requireMfa,
      };
      const route = mode === 'join' ? 'invitation' : 'start';
      const { navigationUrl } = await this.post<{ navigationUrl: string }>(route, body, csrf);
      return checkedNavigation(navigationUrl, accountPortal).href;
    } catch (error) {
      await this.discard();
      throw error;
    }
  }

  async complete(): Promise<Continuation & { result: Result; reopenInvitation?: boolean }> {
    const value = await takeAttempt();
    if (!value) return { result: { outcome: 'restart' } };
    const { tabSecret, mode, ownerKey } = value;
    const { csrf } = await this.bootstrap();
    const headers = completionHeaders(value);
    const result = await this.post<Result>('complete', { tabSecret }, csrf, headers);
    assertExpectedResult(mode, result);
    if (headers['X-Retail-Entry'] && result.outcome === 'second-factor-needed' && result.userId) {
      this.signOuts.signedIn();
      return { result, firstShopUserId: result.userId };
    }
    if (result.outcome === 'signed-in') {
      if (value.requireMfa || value.joined) {
        const refusal = await this.verifyContinuation(value, result.session);
        if (refusal) return { result: { outcome: refusal }, joined: value.joined };
      }
      this.signOuts.signedIn();
    }
    return { result, ownerKey, joined: value.joined, reopenInvitation: mode === 'join' && result.outcome !== 'joined' };
  }

  private matchesOwner(
    { firstShopUserId, owner }: AccountAttempt,
    session: AuthResult,
    current: AccountAttempt['owner'] | null,
  ): boolean {
    if (firstShopUserId) {
      return session.user.id === firstShopUserId && !this.signedOut() && (!current || current.userId === firstShopUserId);
    }
    return !owner || (current?.sessionId === owner.sessionId
      && current.userId === owner.userId
      && session.user.id === owner.userId);
  }

  private async verifyContinuation(attempt: AccountAttempt, session: AuthResult): Promise<Refusal | null> {
    const current = this.auth.sessionIdentity();
    const changed = attempt.joined
      ? !matchesMembership(attempt.joined, session)
      : !this.matchesOwner(attempt, session, current);
    if (!changed && (!attempt.requireMfa || session.ownerVerified === true)) return null;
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
