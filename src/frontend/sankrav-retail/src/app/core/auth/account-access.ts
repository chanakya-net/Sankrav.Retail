import { HttpErrorResponse } from '@angular/common/http';
import { Injectable, signal } from '@angular/core';
import { problemCode } from '@sankrav.retail/api';

export function accessUnavailable(error: unknown): boolean {
  return error instanceof HttpErrorResponse && error.status === 503 && problemCode(error.error) === 'Account.AccessUnavailable';
}

export function needsSecondFactor(error: unknown): boolean {
  return error instanceof HttpErrorResponse && error.status === 403 && problemCode(error.error) === 'Account.SecondFactorNeeded';
}

@Injectable({ providedIn: 'root' })
export class AccountAccess {
  readonly paused = signal(false);
  readonly requireMfa = signal(false);
}
