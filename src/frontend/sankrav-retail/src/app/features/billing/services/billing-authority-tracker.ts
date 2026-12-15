import { HttpErrorResponse } from '@angular/common/http';
import { effect, untracked } from '@angular/core';
import { problemCode } from '@sankrav.retail/api';

import type { BillingAccountAuthority } from './billing-account-authority.service';

export const BILLING_ACCOUNT_ACCESS_DENIED = 'Billing.AccountAccessDenied';

export interface BillingAccountScope {
  readonly userId: string;
  readonly account: string;
}

export function isAuthorizationLoss(error: unknown): error is HttpErrorResponse {
  return error instanceof HttpErrorResponse && (error.status === 401 || error.status === 403);
}

export async function readHttpProblemCode(error: HttpErrorResponse): Promise<string | null> {
  const direct = problemCode(error.error);
  if (direct) {
    return direct;
  }
  try {
    if (error.error instanceof Blob) {
      return problemCode(JSON.parse(await error.error.text()));
    }
    if (typeof error.error === 'string') {
      return problemCode(JSON.parse(error.error));
    }
  } catch {
    return null;
  }
  return null;
}

export async function isBillingAccountAccessDenied(error: unknown): Promise<boolean> {
  return (
    error instanceof HttpErrorResponse &&
    error.status === 403 &&
    (await readHttpProblemCode(error)) === BILLING_ACCOUNT_ACCESS_DENIED
  );
}

export class BillingAuthorityTracker {
  private appliedAuthorityRevision = 0;
  private appliedRecoveryRevision = 0;
  private denialAlert = false;

  constructor(
    private readonly authority: BillingAccountAuthority,
    scope: () => BillingAccountScope | null,
    onReset: (denied: boolean) => void,
    onRecovered: () => void,
  ) {
    effect(() => {
      const current = scope();
      const state = current
        ? untracked(() => this.authority.state(current.userId, current.account))
        : null;
      this.appliedAuthorityRevision = state?.revision ?? 0;
      this.appliedRecoveryRevision = state?.recoveryRevision ?? 0;
      this.denialAlert = !!state?.denied;
      onReset(!!state?.denied);
    });

    effect(() => {
      const current = scope();
      if (!current) {
        return;
      }
      const state = this.authority.state(current.userId, current.account);
      if (state.revision !== this.appliedAuthorityRevision) {
        this.appliedAuthorityRevision = state.revision;
        this.appliedRecoveryRevision = state.recoveryRevision;
        this.denialAlert = state.denied;
        onReset(state.denied);
        return;
      }
      if (state.recoveryRevision !== this.appliedRecoveryRevision) {
        this.appliedRecoveryRevision = state.recoveryRevision;
        if (!state.denied && this.denialAlert) {
          this.denialAlert = false;
          onRecovered();
        }
      }
    });
  }

  clearDenialAlert(): void {
    this.denialAlert = false;
  }

  confirm(scope: BillingAccountScope): void {
    this.authority.confirm(scope.userId, scope.account);
    this.appliedRecoveryRevision = this.authority.state(scope.userId, scope.account).recoveryRevision;
  }

  recordDenial(scope: BillingAccountScope): void {
    this.denialAlert = true;
    this.authority.deny(
      scope.userId,
      scope.account,
      new HttpErrorResponse({
        status: 403,
        error: { code: BILLING_ACCOUNT_ACCESS_DENIED },
      }),
    );
    const updated = this.authority.state(scope.userId, scope.account);
    this.appliedAuthorityRevision = updated.revision;
    this.appliedRecoveryRevision = updated.recoveryRevision;
  }
}
