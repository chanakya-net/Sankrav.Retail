import { HttpErrorResponse } from '@angular/common/http';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';

import { BillingAccountAuthority } from './billing-account-authority.service';
import {
  BILLING_ACCOUNT_ACCESS_DENIED,
  BillingAuthorityTracker,
  type BillingAccountScope,
  isAuthorizationLoss,
  isBillingAccountAccessDenied,
  readHttpProblemCode,
} from './billing-authority-tracker';

describe('BillingAuthorityTracker', () => {
  it('classifies HTTP 401/403 authorization loss and reads problem codes from objects, strings, and Blobs', async () => {
    const deniedObject = new HttpErrorResponse({
      status: 403,
      error: { code: BILLING_ACCOUNT_ACCESS_DENIED },
    });
    const deniedString = new HttpErrorResponse({
      status: 403,
      error: JSON.stringify({ code: BILLING_ACCOUNT_ACCESS_DENIED }),
    });
    const deniedBlob = new HttpErrorResponse({
      status: 403,
      error: new Blob([JSON.stringify({ code: BILLING_ACCOUNT_ACCESS_DENIED })]),
    });
    const serverError = new HttpErrorResponse({ status: 503, error: { code: 'Other' } });

    expect(isAuthorizationLoss(deniedObject)).toBe(true);
    expect(isAuthorizationLoss(serverError)).toBe(false);
    expect(await readHttpProblemCode(deniedObject)).toBe(BILLING_ACCOUNT_ACCESS_DENIED);
    expect(await readHttpProblemCode(deniedString)).toBe(BILLING_ACCOUNT_ACCESS_DENIED);
    expect(await readHttpProblemCode(deniedBlob)).toBe(BILLING_ACCOUNT_ACCESS_DENIED);
    expect(await isBillingAccountAccessDenied(deniedBlob)).toBe(true);
    expect(await isBillingAccountAccessDenied(serverError)).toBe(false);
  });

  it('resets state on scope change and denial, clears denial on recovery, and preserves independent errors', () => {
    TestBed.configureTestingModule({});
    const authority = TestBed.inject(BillingAccountAuthority);
    const scope = signal<BillingAccountScope | null>({ userId: 'u1', account: 'a1' });

    const tracker = new BillingAuthorityTracker(authority, () => scope());
    const rows = tracker.resettable(() => [] as string[]);
    const error = tracker.errorSignal<'denied' | 'transient'>('denied');

    rows.set(['doc-1']);
    expect(rows()).toEqual(['doc-1']);
    expect(error.value()).toBeNull();

    tracker.recordDenial({ userId: 'u1', account: 'a1' });
    expect(rows()).toEqual([]);
    expect(error.value()).toBe('denied');

    tracker.confirm({ userId: 'u1', account: 'a1' });
    expect(error.value()).toBeNull();

    // Independent 401/503 error must survive a sibling recovery.
    tracker.recordDenial({ userId: 'u1', account: 'a1' });
    error.set('denied');
    tracker.confirm({ userId: 'u1', account: 'a1' });
    expect(error.value()).toBe('denied');

    scope.set({ userId: 'u1', account: 'a2' });
    expect(error.value()).toBeNull();
  });
});
