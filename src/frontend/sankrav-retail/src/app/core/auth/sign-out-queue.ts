import { AUTH_ENDPOINTS } from './auth.constants';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { DestroyRef, Injectable, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';

// Only revocation capabilities survive local sign-out. Neither access nor refresh credentials may be queued.
const FRESH = 'retail.freshLogin';
const PREFIX = 'retail.revoke.';
interface Revocation {
  refreshTokenHash: string;
  replacedBySessionId?: string;
}

function readRevocation(raw: string): Revocation | null {
  if (/^[a-zA-Z0-9_-]{43}$/.test(raw)) return { refreshTokenHash: raw };
  try {
    const { refreshTokenHash, replacedBySessionId } = JSON.parse(raw) as Revocation;
    if (!/^[a-zA-Z0-9_-]{43}$/.test(refreshTokenHash) || typeof replacedBySessionId !== 'string') return null;
    return { refreshTokenHash, replacedBySessionId };
  } catch {
    return null;
  }
}

@Injectable({ providedIn: 'root' })
export class SignOutQueue {
  private readonly http = inject(HttpClient);
  private readonly pending = new Map<string, Revocation>();
  private readonly destroyRef = inject(DestroyRef);
  private timer?: ReturnType<typeof setTimeout>;
  private delay = 2_000;
  private active: Promise<void> | null = null;
  readonly notice = signal(false);

  private load(): void {
    try {
      if (localStorage.getItem(FRESH)) this.notice.set(true);
      for (const key of Object.keys(localStorage)) {
        const token = key.startsWith(PREFIX) && localStorage.getItem(key);
        const item = token && readRevocation(token);
        if (item) {
          this.pending.set(key, item);
        }
      }
    } catch {
      // Restricted browser. Continue in memory.
    }
  }

  constructor() {
    this.load();
    const retry = () => void this.flush();
    globalThis.addEventListener('online', retry);
    this.destroyRef.onDestroy(() => {
      globalThis.removeEventListener('online', retry);
      clearTimeout(this.timer);
    });
    if (this.pending.size) {
      queueMicrotask(retry);
    }
  }

  enqueue(refreshTokenHash: string, replacedBySessionId?: string): void {
    if (!replacedBySessionId) this.notice.set(true);
    const key = PREFIX + crypto.randomUUID();
    const item = replacedBySessionId ? { refreshTokenHash, replacedBySessionId } : { refreshTokenHash };
    this.pending.set(key, item);
    try {
      localStorage.setItem(key, replacedBySessionId ? JSON.stringify(item) : refreshTokenHash);
      if (!replacedBySessionId) localStorage.setItem(FRESH, '1');
    } catch {
      // Memory retry remains possible while the tab is open.
    }
  }

  signedOut(): boolean {
    this.load();
    return this.notice();
  }

  private hasSignOut(): boolean {
    return Array.from(this.pending.values()).some(item => !item.replacedBySessionId);
  }

  async beforeLogin(): Promise<boolean> {
    this.load();
    const fresh = this.hasSignOut() || this.notice();
    if (this.pending.size) await this.flush();
    return fresh;
  }

  signedIn(): void {
    if (this.hasSignOut()) return;
    this.notice.set(false);
    try {
      localStorage.removeItem(FRESH);
    } catch {
      // Continue with the in-memory flag.
    }
  }

  flush(): Promise<void> {
    if (this.destroyRef.destroyed) return Promise.resolve();
    this.active ??= this.send().finally(() => {
      this.active = null;
    });
    return this.active;
  }

  private async send(): Promise<void> {
    clearTimeout(this.timer);
    for (const [key, item] of this.pending) {
      try {
        await firstValueFrom(this.http.post(AUTH_ENDPOINTS.revokeToken, item, { timeout: 12_000, redirect: 'error' }));
      } catch (error) {
        if (!(error instanceof HttpErrorResponse && [400, 401, 410].includes(error.status))) {
          continue;
        }
      }
      this.pending.delete(key);
      try {
        localStorage.removeItem(key);
      } catch {
        // Repeating the revocation is safe.
      }
    }
    if (this.pending.size && !this.destroyRef.destroyed) {
      this.timer = setTimeout(() => void this.flush(), this.delay);
      this.delay = Math.min(60_000, this.delay * 2);
    }
  }
}
