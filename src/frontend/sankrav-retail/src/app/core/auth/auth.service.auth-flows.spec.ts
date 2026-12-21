import { firstValueFrom } from 'rxjs';
import { TestBed } from '@angular/core/testing';
import { AccountAccess } from './account-access';
import { digest } from './account-digest';
import { describe, expect, it, vi } from 'vitest';

import { AUTH_ENDPOINTS } from './auth.constants';
import type { AuthSession } from './auth.models';
import { createAuthServiceTestHarness, buildAuthResult, buildSession } from './auth.service.test-utils';

describe('AuthService (auth flows)', () => {
  const t = createAuthServiceTestHarness();

  it('signOut revokes refresh token and clears session', async () => {
    t.storage.loadSession.mockReturnValueOnce({
      ...buildAuthResult(),
      rememberMe: true,
      activeShopId: null,
      shops: [],
      user: buildAuthResult().user,
    } as unknown as AuthSession);
    const { service, http } = t.setup();

    service.signOut().subscribe();

    await vi.waitFor(() => expect(service.session()).toBeNull());
    const request = http.expectOne(AUTH_ENDPOINTS.revokeToken);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ refreshTokenHash: await digest('refresh-token') });
    request.flush({});

    expect(t.storage.clearSession).toHaveBeenCalledTimes(1);
    expect(service.session()).toBeNull();

    http.verify();
  });

  it('pauses on stale evidence without signing out or granting offline grace', async () => {
    t.storage.loadSession.mockReturnValue(buildSession({ accessTokenExpiresAt: new Date(Date.now() - 1_000).toISOString() }));
    const { service, http } = t.setup();
    const status = firstValueFrom(service.bootstrapSessionWithStatus());
    http.expectOne(AUTH_ENDPOINTS.refreshToken).flush(
      { code: 'Account.AccessUnavailable' }, { status: 503, statusText: 'Service Unavailable' },
    );
    expect(await status).toBe('ACCESS_PAUSED');
    expect(t.storage.clearSession).not.toHaveBeenCalled();
    expect(service.hasRefreshToken()).toBe(true);
    http.verify();
  });

  it('queues the displaced session with its replacement ID during admission', async () => {
    const previous = buildSession({ sessionId: 'old' });
    t.storage.loadSession.mockReturnValueOnce(previous);
    const { service, http } = t.setup();
    const sessionId = 'af9e9124-86e1-4aef-9e53-4d1cee4ca53b';
    await service.applyAuthResult(buildAuthResult({ sessionId, refreshToken: 'next' }));
    const request = http.expectOne(AUTH_ENDPOINTS.revokeToken);
    expect(request.request.body).toEqual({ refreshTokenHash: await digest(previous.refreshToken), replacedBySessionId: sessionId });
    request.flush(null);
    expect(service.session()?.sessionId).toBe(sessionId);
    await service.applyAuthResult(buildAuthResult({ sessionId, refreshToken: 'newer' }));
    http.verify();
  });

  it('revokes a weak session when refresh discovers an Owner promotion and requests guided sign-in', async () => {
    t.storage.loadSession.mockReturnValueOnce(buildSession({ sessionId: 'weak' }));
    const { service, http } = t.setup();
    const refresh = firstValueFrom(service.refreshAccessToken());
    http.expectOne(AUTH_ENDPOINTS.refreshToken).flush(
      { code: 'Account.SecondFactorNeeded' }, { status: 403, statusText: 'Forbidden' },
    );
    await vi.waitFor(() => expect(service.session()).toBeNull());
    http.expectOne(AUTH_ENDPOINTS.revokeToken).flush(null);
    await expect(refresh).rejects.toMatchObject({ status: 403 });
    expect(TestBed.inject(AccountAccess).requireMfa()).toBe(true);
    expect(t.router.navigateByUrl).toHaveBeenCalledWith('/login');
    http.verify();
  });
});
