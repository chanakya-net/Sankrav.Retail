import { Injectable } from '@angular/core';

import type { AuthSession } from './auth.models';

const LOCAL_SESSION_KEY = 'inventory.auth.session.local';
const SESSION_SESSION_KEY = 'inventory.auth.session.temporary';
const LANGUAGE_KEY = 'inventory.preferences.language';

@Injectable({ providedIn: 'root' })
export class AuthStorage {
  loadSession(): AuthSession | null {
    return this.tryRead(() => this.readSessionFromStorage(localStorage, LOCAL_SESSION_KEY))
      ?? this.tryRead(() => this.readSessionFromStorage(sessionStorage, SESSION_SESSION_KEY));
  }

  saveSession(session: AuthSession): void {
    this.clearSession();

    if (session.rememberMe) {
      localStorage.setItem(LOCAL_SESSION_KEY, JSON.stringify(session));
      return;
    }

    sessionStorage.setItem(SESSION_SESSION_KEY, JSON.stringify(session));
  }

  clearSession(): void {
    localStorage.removeItem(LOCAL_SESSION_KEY);
    sessionStorage.removeItem(SESSION_SESSION_KEY);
  }

  saveLanguage(language: string): void {
    localStorage.setItem(LANGUAGE_KEY, language);
  }

  getLanguage(): string {
    return this.tryRead(() => localStorage.getItem(LANGUAGE_KEY)) ?? 'en-IN';
  }

  clearLanguage(): void {
    localStorage.removeItem(LANGUAGE_KEY);
  }

  private tryRead<T>(read: () => T): T | null {
    try {
      return read();
    } catch {
      return null;
    }
  }

  private readSessionFromStorage(storage: Storage, key: string): AuthSession | null {
    const raw = storage.getItem(key);
    if (!raw) {
      return null;
    }

    try {
      const parsed = JSON.parse(raw) as Partial<AuthSession>;

      if (!parsed.accessToken || !parsed.refreshToken || !parsed.accessTokenExpiresAt || !parsed.refreshTokenExpiresAt || !parsed.user) {
        storage.removeItem(key);
        return null;
      }

      return {
        accessToken: parsed.accessToken,
        refreshToken: parsed.refreshToken,
        accessTokenExpiresAt: parsed.accessTokenExpiresAt,
        refreshTokenExpiresAt: parsed.refreshTokenExpiresAt,
        rememberMe: parsed.rememberMe ?? key === LOCAL_SESSION_KEY,
        user: parsed.user,
        activeShopId: parsed.activeShopId ?? null,
        shops: parsed.shops ?? [],
        // Which device session this is. Dropping it would leave a reloaded tab unable to recognise
        // a renewal another tab made for the same session.
        sessionId: parsed.sessionId ?? null,
        ownerVerified: typeof parsed.ownerVerified === 'boolean' ? parsed.ownerVerified : undefined,
      };
    } catch {
      storage.removeItem(key);
      return null;
    }
  }
}
