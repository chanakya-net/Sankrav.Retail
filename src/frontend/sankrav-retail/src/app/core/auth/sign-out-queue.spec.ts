import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import { AUTH_ENDPOINTS } from './auth.constants';
import { SignOutQueue } from './sign-out-queue';

const revocation = 'h'.repeat(43);

function setup() {
  TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
  return { queue: TestBed.inject(SignOutQueue), http: TestBed.inject(HttpTestingController) };
}

// The test DOM provides a fully enumerable Storage instance through sessionStorage.
beforeEach(() => {
  sessionStorage.clear();
  vi.stubGlobal('localStorage', sessionStorage);
});

afterEach(() => {
  TestBed.resetTestingModule();
  vi.restoreAllMocks();
  vi.useRealTimers();
  localStorage.clear();
  vi.unstubAllGlobals();
});

describe('durable sign-out', () => {
  it('survives reload and requires fresh sign-in even after a successful retry', async () => {
    const { queue, http } = setup();
    queue.enqueue(revocation);
    const first = queue.flush();
    const request = http.expectOne(AUTH_ENDPOINTS.revokeToken);
    expect(request.request.body).toEqual({ refreshTokenHash: revocation });
    request.flush(null, { status: 503, statusText: 'unavailable' });
    await first;
    queue.signedIn();
    expect(localStorage.getItem('retail.freshLogin')).toBe('1');
    TestBed.resetTestingModule();
    const restored = setup();
    await Promise.resolve();
    restored.http.expectOne(AUTH_ENDPOINTS.revokeToken).flush(null);
    await restored.queue.flush();
    expect(await restored.queue.beforeLogin()).toBe(true);
    restored.queue.signedIn();
    expect(await restored.queue.beforeLogin()).toBe(false);
    expect(JSON.stringify(localStorage)).not.toContain(revocation);
    restored.http.verify();
  });

  it('coalesces concurrent flushes and stops retrying a terminal refusal', async () => {
    vi.useFakeTimers();
    const { queue, http } = setup();
    queue.enqueue(revocation);
    const first = queue.flush();
    expect(queue.flush()).toBe(first);
    http.expectOne(AUTH_ENDPOINTS.revokeToken).flush(null, { status: 503, statusText: 'unavailable' });
    await first;
    await vi.advanceTimersByTimeAsync(2_000);
    http.expectOne(AUTH_ENDPOINTS.revokeToken).flush(null, { status: 410, statusText: 'gone' });
    await queue.flush();
    await vi.advanceTimersByTimeAsync(60_000);
    expect(await queue.beforeLogin()).toBe(true);
    http.verify();
  });

  it('keeps retrying in memory when storage is unavailable', async () => {
    const { queue, http } = setup();
    vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
      throw new Error('denied');
    });
    queue.enqueue(revocation);
    const fresh = queue.beforeLogin();
    http.expectOne(AUTH_ENDPOINTS.revokeToken).flush(null);
    expect(await fresh).toBe(true);
    http.verify();
  });
});

describe('Sign-out versus session replacement', () => {
  it('observes a logout from another tab before deciding on automatic entry', () => {
    const { queue } = setup();
    expect(queue.signedOut()).toBe(false);
    localStorage.setItem('retail.freshLogin', '1');
    expect(queue.signedOut()).toBe(true);
  });

  it('a pending replacement cannot force a fresh primary login', async () => {
    const { queue, http } = setup();
    const replacement = 'af9e9124-86e1-4aef-9e53-4d1cee4ca53b';
    localStorage.setItem('retail.freshLogin', '1');
    expect(queue.signedOut()).toBe(true);
    queue.enqueue(revocation, replacement);
    queue.signedIn();
    expect(queue.signedOut()).toBe(false);
    const fresh = queue.beforeLogin();
    http.expectOne(AUTH_ENDPOINTS.revokeToken).flush(null);
    expect(await fresh).toBe(false);
    http.verify();
  });

  it('replays only the digest and the replacing session ID after a reload', async () => {
    const { queue } = setup();
    const replacedBySessionId = 'af9e9124-86e1-4aef-9e53-4d1cee4ca53b';
    queue.enqueue(revocation, replacedBySessionId);
    TestBed.resetTestingModule();
    const restored = setup();
    await Promise.resolve();
    const retry = restored.http.expectOne(AUTH_ENDPOINTS.revokeToken);
    expect(retry.request.body).toEqual({ replacedBySessionId, refreshTokenHash: revocation });
    retry.flush(null);
    await restored.queue.flush();
    expect(await restored.queue.beforeLogin()).toBe(false);
    restored.http.verify();
  });
});
