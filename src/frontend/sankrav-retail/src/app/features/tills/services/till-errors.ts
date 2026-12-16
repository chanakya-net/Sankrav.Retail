import { HttpErrorResponse } from '@angular/common/http';
import { problemCode } from '@sankrav.retail/api';

import { classifyFinancialOperationFailure } from '../../../core/services/financial-operation-intent.service';
import { operatingAccessErrorKey } from '../../billing/status/operating-access-hint.service';
import { PendingTillActionError } from './till.service';

const TILL_ERROR_KEYS: Readonly<Record<string, string>> = {
  'Till.AlreadyReviewed': 'tills.errors.alreadyReviewed',
  'Till.Busy': 'tills.errors.busy',
  'Till.CashierAlreadyOpen': 'tills.errors.cashierAlreadyOpen',
  'Till.CashierMismatch': 'tills.errors.cashierMismatch',
  'Till.CloseReasonRequired': 'tills.varianceReason',
  'Till.Disabled': 'tills.disabled',
  'Till.Forbidden': 'tills.errors.forbidden',
  'Till.NotFound': 'tills.errors.notFound',
  'Till.Overdue': 'tills.overdueWarning',
  'Till.OverdueVarianceRequiresOwner': 'tills.errors.overdueVarianceRequiresOwner',
  'Till.OverrideReasonRequired': 'tills.overrideRequired',
  'Till.ReasonRequired': 'tills.errors.transferRequired',
  'Till.SessionClosed': 'tills.errors.sessionClosed',
  'Till.SessionNotFound': 'tills.errors.sessionNotFound',
  'Till.VersionConflict': 'tills.errors.versionConflict',
};

export function tillActionErrorKey(error: unknown): string {
  const accessKey = operatingAccessErrorKey(error);
  if (accessKey) {
    return accessKey;
  }
  if (error instanceof PendingTillActionError) {
    return 'tills.pendingRecovery';
  }
  if (error instanceof HttpErrorResponse) {
    const code = problemCode(error.error);
    if (code && Object.hasOwn(TILL_ERROR_KEYS, code)) {
      return TILL_ERROR_KEYS[code];
    }
    if (classifyFinancialOperationFailure(error) === 'rejected') {
      return 'tills.errors.requestRejected';
    }
  }
  return 'tills.unknown';
}
