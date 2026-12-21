import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { afterEach, describe, expect, it, vi } from 'vitest';

import { AccountNavigation } from './account-navigation';
import { AuthService } from './auth.service';
import { OwnerIntent } from './owner-intent';

function setup() {
  const assign = vi.fn();
  vi.stubGlobal('location', { assign });
  let signedIn = true;
  const signOut = vi.fn(() => {
    signedIn = false;
    return of(undefined);
  });
  const start = vi.fn().mockRejectedValueOnce(new Error('busy')).mockResolvedValue('https://accounts.example/sign-in');
  const session = () => signedIn ? { user: { id: 'user' }, sessionId: 'session', activeShopId: null } : null;
  TestBed.configureTestingModule({ providers: [
    { provide: AuthService, useValue: { session, signOut } },
    { provide: AccountNavigation, useValue: { start } },
  ] });
  const returnToRetail = () => {
    signedIn = true;
  };
  return { owner: TestBed.inject(OwnerIntent), signOut, start, assign, returnToRetail };
}

afterEach(() => {
  sessionStorage.clear();
  TestBed.resetTestingModule();
  vi.unstubAllGlobals();
});

describe('Owner continuation', () => {
  it('consumes and rejects a draft from another source shop or past its deadline', () => {
    const { owner } = setup();
    const record = {
      key: 'key', userId: 'user', sourceShopId: null, expires: Date.now() + 60_000,
      action: { kind: 'create', payload: { name: 'Shop' } },
    };
    sessionStorage.setItem('retail.account.owner', JSON.stringify({ ...record, sourceShopId: 'other' }));
    owner.authorize('key', 'user');
    expect(owner.hasShopDraft('user')).toBe(false);
    expect(owner.take('user')).toBeNull();

    sessionStorage.setItem('retail.account.owner', JSON.stringify(record));
    owner.authorize('key', 'user');
    expect(owner.hasShopDraft('user')).toBe(true);
    const now = vi.spyOn(Date, 'now').mockReturnValue(record.expires);
    expect(owner.hasShopDraft('user')).toBe(false);
    expect(owner.take('user')).toBeNull();
    now.mockRestore();
    sessionStorage.setItem('retail.account.owner', JSON.stringify(record));
    owner.authorize('key', 'user');
    expect(owner.hasShopDraft('another')).toBe(false);
    expect(owner.take('user')).toBeNull();
  });

  it('retries after failed navigation without signing out twice or replacing the shop draft', async () => {
    const { owner, signOut, start, assign, returnToRetail } = setup();
    const payload = { name: 'Shop', address: 'A', city: 'B', state: 'C', pincode: '123456' };
    await owner.proceed({ kind: 'create', payload });
    expect(owner.prompt()).toBeNull();
    expect(owner.failed()).toBe(true);
    const key = owner.pendingKey();
    expect(key).toBeTruthy();
    await owner.proceed();
    expect(signOut).toHaveBeenCalledTimes(1);
    expect(start.mock.calls).toEqual([['web', null, true, key], ['web', null, true, key]]);
    expect(assign).toHaveBeenCalledExactlyOnceWith('https://accounts.example/sign-in');
    returnToRetail();
    owner.authorize(key, 'user');
    expect(owner.take('user')).toMatchObject({ kind: 'create', payload });
    expect(owner.take('user')).toBeNull();
  });
});
