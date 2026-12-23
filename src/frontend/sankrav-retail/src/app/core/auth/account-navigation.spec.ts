import { HttpClient } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { IDBFactory, IDBKeyRange } from 'fake-indexeddb';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { of } from 'rxjs';

import { AccountNavigation, checkedNavigation } from './account-navigation';
import { digest } from './account-digest';
import { captureEntry, takeEntry } from './account-entry';
import { OwnerIntent } from './owner-intent';
import { AuthService } from './auth.service';
import { SignOutQueue } from './sign-out-queue';

const portal = 'https://accounts.example.test';
const csrf = 'csrf';
const navigationUrl = portal + '/authorize';
const handoff = 'private-handoff';

function setup(outcome = 'signed-in', session?: object, details?: object) {
  vi.stubGlobal('indexedDB', new IDBFactory());
  vi.stubGlobal('IDBKeyRange', IDBKeyRange);
  const post = vi.fn((url: string, body: object, options: unknown) => {
    expect(body).toBeDefined();
    expect(options).toMatchObject({ headers: { 'X-CSRF': csrf } });
    if (url.endsWith('/complete')) return of({ outcome, session, ...details });
    if (url.endsWith('/bind')) return of({ requireMfa: true, forceFresh: true });
    return of({ navigationUrl });
  });
  const get = vi.fn(() => of({ csrf, accountPortal: portal }));
  const signedIn = vi.fn();
  const signedOut = vi.fn(() => false);
  const sessionIdentity = vi.fn<() => { userId: string; sessionId: string } | null>(() => ({ userId: 'user', sessionId: 'old' }));
  const enqueue = vi.fn();
  TestBed.configureTestingModule({ providers: [
    { provide: HttpClient, useValue: { post, get } },
    { provide: AuthService, useValue: { session: () => null, sessionIdentity } },
    { provide: SignOutQueue, useValue: { beforeLogin: async () => false, signedIn, signedOut, enqueue, flush: vi.fn() } },
  ] });
  return { post, get, signedIn, signedOut, sessionIdentity, enqueue, account: TestBed.inject(AccountNavigation) };
}

afterEach(() => {
  vi.unstubAllGlobals();
  sessionStorage.clear();
  history.replaceState(null, '', '/');
  TestBed.resetTestingModule();
});

describe('Sankrav Account browser flow', () => {
  it('sends a digest, uses a fresh CSRF token at completion and consumes the tab secret once', async () => {
    const { post, get, signedIn, account } = setup();
    expect(await account.start('web', null)).toBe(navigationUrl);
    const envelope = JSON.stringify(sessionStorage);
    expect((await account.complete()).result.outcome).toBe('signed-in');
    expect((await account.complete()).result.outcome).toBe('restart');
    expect(signedIn).toHaveBeenCalledTimes(1);
    expect(get).toHaveBeenCalledTimes(2);
    expect(post.mock.calls[1][2]).toMatchObject({ headers: { 'X-Retail-Entry': 'first-shop' } });
    expect(post).toHaveBeenCalledTimes(2);
    const tabSecret = (post.mock.calls[1][1] as { tabSecret: string }).tabSecret;
    expect(post.mock.calls[0][1]).toEqual({
      tabDigest: await digest(tabSecret), returnPage: '/login', forceFresh: false, sharedDevice: false, requireMfa: false,
    });
    for (const [, , options] of post.mock.calls) {
      expect(options).toMatchObject({ headers: { 'X-CSRF': csrf }, cache: 'no-store', redirect: 'error' });
    }
    expect(envelope).not.toContain(tabSecret);
    expect(envelope).not.toContain('tabSecret');
    expect(JSON.stringify(sessionStorage)).not.toContain(tabSecret);
  });
});

describe('Invitation membership and ordinary sign-in', () => {
  const joined = { userId: 'joined-user', shopId: 'joined-shop' };

  it('only grants membership on the invitation attempt and never marks it as signed in', async () => {
    const { account, post, signedIn } = setup('joined', undefined, joined);
    await account.start('join', handoff);
    expect((await account.complete()).result).toMatchObject({ outcome: 'joined', ...joined });
    expect(post.mock.calls[1][2]).toMatchObject({ headers: { 'X-CSRF': csrf } });
    expect(signedIn).not.toHaveBeenCalled();
    expect((await account.complete()).result.outcome).toBe('restart');
  });

  it.each([
    ['web', 'joined'], ['app', 'joined'], ['join', 'signed-in'], ['join', 'app-return'],
  ] as const)('refuses a %s attempt returning %s', async (mode, outcome) => {
    const { account, signedIn } = setup(outcome, undefined, joined);
    await account.start(mode, 'x'.repeat(43));
    await expect(account.complete()).rejects.toThrow();
    expect(signedIn).not.toHaveBeenCalled();
  });

  it('directs invitees to reopen the invitation when verification is incomplete', async () => {
    const { account } = setup('second-factor-needed');
    await account.start('join', handoff);
    expect(await account.complete()).toMatchObject({ reopenInvitation: true });
  });

  it.each([
    ['joined-user', 'joined-shop', true, 'signed-in'],
    ['other', 'joined-shop', true, 'access-denied'],
    ['joined-user', 'other', true, 'access-denied'],
    ['joined-user', 'joined-shop', false, 'access-denied'],
  ])('checks ordinary sign-in for user=%s shop=%s member=%s', async (id, activeShopId, member, outcome) => {
    const session = { user: { id }, activeShopId, shops: member ? [{ shopId: joined.shopId }] : [], refreshToken: 'new' };
    const { account, post, signedIn, enqueue } = setup('signed-in', session);
    await account.start('web', null, false, { joined });
    const envelope = JSON.stringify(sessionStorage);
    expect(envelope).not.toContain(joined.shopId);
    expect(envelope).not.toContain(joined.userId);
    expect((await account.complete()).result.outcome).toBe(outcome);
    expect(post.mock.calls[0][0]).toMatch(/identity\/start$/);
    expect(post.mock.calls[0][1]).not.toHaveProperty('handoff');
    expect((post.mock.calls[1][2] as { headers: object }).headers).toEqual({
      'X-CSRF': csrf, 'X-Retail-Joined-User': joined.userId, 'X-Retail-Joined-Shop': joined.shopId,
    });
    expect(signedIn).toHaveBeenCalledTimes(outcome === 'signed-in' ? 1 : 0);
    if (outcome === 'access-denied') expect(enqueue).toHaveBeenCalledWith(await digest('new'), 'old');
  });
});

describe('Owner verification', () => {
  it.each([
    ['user', false, 'signed-in'],
    ['other', false, 'access-denied'],
    ['user', true, 'access-denied'],
  ] as const)('binds first-shop setup to %s after another tab clears its session, logout=%s', async (id, logout, expected) => {
    const { account, sessionIdentity, signedOut, enqueue } = setup('signed-in', {
      user: { id }, ownerVerified: true, refreshToken: 'returned',
    });
    await account.start('web', null, true, { firstShopUserId: 'user' });
    sessionIdentity.mockReturnValue(null);
    signedOut.mockReturnValue(logout);
    expect((await account.complete()).result.outcome).toBe(expected);
    if (expected === 'signed-in') expect(enqueue).not.toHaveBeenCalled();
    else expect(enqueue).toHaveBeenCalledWith(await digest('returned'), undefined);
    // An ordinary retry is independent of the consumed attempt.
    await account.start('web', null);
    expect((await account.complete()).result.outcome).toBe('signed-in');
  });

  it.each([
    ['user', true, 'old', 'signed-in'],
    ['other', true, 'old', 'access-denied'],
    ['user', true, 'changed', 'access-denied'],
    ['user', false, 'old', 'second-factor-needed'],
  ] as const)('checks guided proof for %s, strong=%s, session=%s', async (id, ownerVerified, sessionId, expected) => {
    const session = { user: { id }, ownerVerified, refreshToken: 'refresh' };
    const { account, post, sessionIdentity, enqueue } = setup('signed-in', session);
    await account.start('web', null, true);
    expect(post.mock.calls[0][1]).toMatchObject({ requireMfa: true, forceFresh: false });
    sessionIdentity.mockReturnValue({ userId: 'user', sessionId });
    expect((await account.complete()).result.outcome).toBe(expected);
    if (expected === 'signed-in') expect(enqueue).not.toHaveBeenCalled();
    else expect(enqueue).toHaveBeenCalledWith(await digest('refresh'), sessionId);
  });
});

describe('Account attempt isolation', () => {
  it.each(['web', 'app', 'join'] as const)('a new %s start retires the previous tab key', async (mode) => {
    const { account, post } = setup();
    await account.start('web', null);
    const previous = sessionStorage.getItem('retail.account.attempt');
    if (!previous) throw new Error('Expected a protected attempt');
    await account.start(mode, 'x'.repeat(43));
    expect(sessionStorage.getItem('retail.account.attempt')).not.toBe(previous);
    sessionStorage.setItem('retail.account.attempt', previous);
    expect((await account.complete()).result.outcome).toBe('restart');
    expect(post.mock.calls.some(([url]) => url.endsWith('/complete'))).toBe(false);
  });

  it('removes the join fragment immediately and never persists a handoff', async () => {
    const { post, account } = setup('access-denied');
    history.replaceState(null, '', '/join#' + handoff);
    captureEntry();
    expect(location.hash).toBe('');
    await account.start('join', takeEntry());
    expect(takeEntry()).toBeNull();
    expect(post.mock.calls[0][0]).toMatch(/identity\/invitation$/);
    expect(post.mock.calls[0][1]).toEqual({ handoff, tabDigest: expect.any(String) });
    expect(JSON.stringify(sessionStorage)).not.toContain(handoff);
    expect((await account.complete()).result.outcome).toBe('access-denied');
    expect(post).toHaveBeenCalledTimes(2);
  });

  it('binds the installation first, requests its flags and refuses a web session at app completion', async () => {
    const { post, signedIn, account } = setup();
    const attempt = 'x'.repeat(43);
    await account.start('app', attempt);
    expect(post.mock.calls[0][0]).toMatch(/app\/bind$/);
    expect(post.mock.calls[0][1]).toEqual({ attempt });
    expect(post.mock.calls[1][1]).toMatchObject({ requireMfa: true, forceFresh: true, returnPage: '/app-return' });
    await expect(account.complete()).rejects.toThrow();
    expect(signedIn).not.toHaveBeenCalled();
  });

  it.each(['http://accounts.example.test', portal + '.other.test', 'https://guest@accounts.example.test'])(
    'rejects an untrusted navigation %s', (url) => expect(() => checkedNavigation(url, portal)).toThrow(),
  );

  it('resumes an owner action once and only under the initiating account and attempt', () => {
    setup();
    const owner = TestBed.inject(OwnerIntent);
    const action = { kind: 'switch', shopId: 'shop' };
    const record = JSON.stringify({ action, key: 'nonce', userId: 'user', expires: Date.now() + 60_000 });
    for (const [key, userId] of [['wrong', 'user'], ['nonce', 'other']]) {
      sessionStorage.setItem('retail.account.owner', record);
      owner.authorize(key, userId);
      expect(owner.take(userId)).toBeNull();
    }
    sessionStorage.setItem('retail.account.owner', record);
    owner.authorize('nonce', 'user');
    expect(owner.take('user')).toEqual(action);
    expect(owner.take('user')).toBeNull();
  });
});
