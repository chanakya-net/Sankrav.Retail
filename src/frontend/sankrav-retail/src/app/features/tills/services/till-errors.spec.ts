import { HttpErrorResponse } from '@angular/common/http';
import { describe, expect, it } from 'vitest';

import { tillActionErrorKey } from './till-errors';
import { PendingTillActionError } from './till.service';

describe('tillActionErrorKey', () => {
  it.each([
    ['Till.AlreadyReviewed', 'tills.errors.alreadyReviewed'],
    ['Till.Busy', 'tills.errors.busy'],
    ['Till.CashierAlreadyOpen', 'tills.errors.cashierAlreadyOpen'],
    ['Till.CashierMismatch', 'tills.errors.cashierMismatch'],
    ['Till.CloseReasonRequired', 'tills.varianceReason'],
    ['Till.Disabled', 'tills.disabled'],
    ['Till.Forbidden', 'tills.errors.forbidden'],
    ['Till.NotFound', 'tills.errors.notFound'],
    ['Till.Overdue', 'tills.overdueWarning'],
    ['Till.OverdueVarianceRequiresOwner', 'tills.errors.overdueVarianceRequiresOwner'],
    ['Till.OverrideReasonRequired', 'tills.overrideRequired'],
    ['Till.ReasonRequired', 'tills.errors.transferRequired'],
    ['Till.SessionClosed', 'tills.errors.sessionClosed'],
    ['Till.SessionNotFound', 'tills.errors.sessionNotFound'],
    ['Till.VersionConflict', 'tills.errors.versionConflict'],
  ])('maps backend problem code %s to %s', (code, expectedKey) => {
    const error = new HttpErrorResponse({ status: 409, error: { code } });
    expect(tillActionErrorKey(error)).toBe(expectedKey);
  });

  it('prefers licence access keys over generic till codes', () => {
    const error = new HttpErrorResponse({ status: 403, error: { code: 'Licence.Expired' } });
    expect(tillActionErrorKey(error)).toBe('billing.status.tradingAuthority.expired');
  });

  it('maps PendingTillActionError to pendingRecovery', () => {
    const error = new PendingTillActionError('open:u:1', 'op-1', { operationKey: 'op-1' });
    expect(tillActionErrorKey(error)).toBe('tills.pendingRecovery');
  });

  it('maps unmapped definite 4xx rejections to requestRejected and uncertain failures to unknown', () => {
    expect(tillActionErrorKey(new HttpErrorResponse({ status: 400, error: { code: 'Other.Invalid' } }))).toBe(
      'tills.errors.requestRejected',
    );
    expect(tillActionErrorKey(new HttpErrorResponse({ status: 500 }))).toBe('tills.unknown');
    expect(tillActionErrorKey(new HttpErrorResponse({ status: 0 }))).toBe('tills.unknown');
    expect(tillActionErrorKey(new Error('network failure'))).toBe('tills.unknown');
  });
});
