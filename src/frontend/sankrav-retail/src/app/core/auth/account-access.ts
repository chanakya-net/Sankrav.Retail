import { HttpErrorResponse } from '@angular/common/http';
import { Injectable, signal } from '@angular/core';
import { problemCode } from '@sankrav.retail/api';

export function accessUnavailable(error: unknown): boolean {
  return error instanceof HttpErrorResponse && error.status === 503 && problemCode(error.error) === 'Account.AccessUnavailable';
}

@Injectable({ providedIn: 'root' })
export class AccountAccess {
  readonly paused = signal(false);
}
