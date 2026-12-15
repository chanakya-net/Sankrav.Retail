import { HttpErrorResponse } from '@angular/common/http';
import { Injectable, signal } from '@angular/core';
import { problemCode } from '@sankrav.retail/api';

export const BILLING_ACCOUNT_ACCESS_DENIED = 'Billing.AccountAccessDenied';

export interface BillingAccountAuthorityState {
  readonly revision: number;
  readonly denied: boolean;
  readonly recoveryRevision: number;
}

const INITIAL: BillingAccountAuthorityState = { revision: 0, denied: false, recoveryRevision: 0 };

@Injectable({ providedIn: 'root' })
export class BillingAccountAuthority {
  private readonly states = signal(new Map<string, BillingAccountAuthorityState>());

  state(user: string, account: string): BillingAccountAuthorityState {
    return this.states().get(JSON.stringify([user, account])) ?? INITIAL;
  }

  deny(user: string, account: string, failure: unknown): boolean {
    if (!(failure instanceof HttpErrorResponse) || failure.status !== 403 ||
        problemCode(failure.error) !== BILLING_ACCOUNT_ACCESS_DENIED) return false;
    const current = this.state(user, account);
    this.set(user, account, {
      revision: current.revision + 1,
      denied: true,
      recoveryRevision: current.recoveryRevision,
    });
    return true;
  }

  confirm(user: string, account: string): void {
    const current = this.state(user, account);
    if (!current.denied) return;
    this.set(user, account, {
      revision: current.revision,
      denied: false,
      recoveryRevision: current.recoveryRevision + 1,
    });
  }

  private set(user: string, account: string, next: BillingAccountAuthorityState): void {
    this.states.update(states => new Map(states).set(JSON.stringify([user, account]), next));
  }
}
