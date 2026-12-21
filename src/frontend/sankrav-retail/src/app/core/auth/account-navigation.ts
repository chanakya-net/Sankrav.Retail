import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import type { AuthResult } from './auth.models';
import { digest, encode } from './account-digest';
import { API_BASE_URL } from './auth.constants';
import { SignOutQueue } from './sign-out-queue';

const ATTEMPT = 'retail.account.attempt';
const BASE = API_BASE_URL + '/identity/';
const RANDOM = /^[A-Za-z0-9_-]{43}$/;

interface Bootstrap {
  csrf: string;
  accountPortal: string;
}

type Mode = 'web' | 'join' | 'app';
interface Attempt {
  tabSecret: string;
  mode: Mode;
  ownerKey?: string;
}

export type Refusal = 'restart' | 'access-denied' | 'email-needed' | 'second-factor-needed' | 'unavailable';
type Result =
  | { outcome: Refusal }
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

@Injectable({ providedIn: 'root' })
export class AccountNavigation {
  private readonly signOuts = inject(SignOutQueue);
  private readonly http = inject(HttpClient);

  async bootstrap(): Promise<Bootstrap> {
    const result = await firstValueFrom(this.http.get<Bootstrap>(BASE + 'bootstrap', { cache: 'no-store', redirect: 'error' }));
    checkedNavigation(result.accountPortal, result.accountPortal);
    return result;
  }

  async start(mode: Mode, entry: string | null, requireMfa = false, ownerKey?: string): Promise<string> {
    this.discard();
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
    const attempt: Attempt = { tabSecret, mode, ownerKey };
    sessionStorage.setItem(ATTEMPT, JSON.stringify(attempt));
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
      this.discard();
      throw error;
    }
  }

  async complete(): Promise<{ result: Result; ownerKey?: string }> {
    const value = sessionStorage.getItem(ATTEMPT);
    this.discard();
    if (!value) return { result: { outcome: 'restart' } };
    const { tabSecret, mode, ownerKey } = JSON.parse(value) as Attempt;
    const { csrf } = await this.bootstrap();
    const result = await this.post<Result>('complete', { tabSecret }, csrf);
    if (mode === 'app' && result.outcome === 'signed-in') throw new Error('Unexpected session');
    if (mode !== 'app' && result.outcome === 'app-return') throw new Error('Unexpected link');
    if (result.outcome === 'signed-in') this.signOuts.signedIn();
    return { result, ownerKey };
  }

  discard(): void {
    sessionStorage.removeItem(ATTEMPT);
  }

  private post<T>(path: string, body: object, csrf: string): Promise<T> {
    return firstValueFrom(this.http.post<T>(BASE + path, body, {
      headers: { 'X-CSRF': csrf }, cache: 'no-store', redirect: 'error',
    }));
  }
}
