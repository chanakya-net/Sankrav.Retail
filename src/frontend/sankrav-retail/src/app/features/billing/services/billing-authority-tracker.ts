import { HttpErrorResponse } from '@angular/common/http';
import { type Signal, type WritableSignal, computed, linkedSignal } from '@angular/core';
import { problemCode } from '@sankrav.retail/api';

import {
  BILLING_ACCOUNT_ACCESS_DENIED,
  type BillingAccountAuthority,
} from './billing-account-authority.service';

export { BILLING_ACCOUNT_ACCESS_DENIED };

export interface BillingAccountScope {
  readonly userId: string;
  readonly account: string;
}

export interface BillingAuthorityResetEpoch<S extends BillingAccountScope> {
  readonly scope: S | null;
  readonly revision: number;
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

export class BillingAuthorityTracker<S extends BillingAccountScope = BillingAccountScope> {
  readonly resetEpoch: Signal<BillingAuthorityResetEpoch<S>>;

  constructor(
    private readonly authority: BillingAccountAuthority,
    scope: () => S | null,
  ) {
    this.resetEpoch = computed(
      () => {
        const current = scope();
        const state = current ? this.authority.state(current.userId, current.account) : null;
        return { scope: current, revision: state?.revision ?? 0 };
      },
      { equal: (a, b) => a.scope === b.scope && a.revision === b.revision },
    );
  }

  resettable<T>(initial: () => T): WritableSignal<T> {
    return linkedSignal({ source: this.resetEpoch, computation: initial });
  }

  errorSignal<E>(deniedError: E): {
    readonly value: Signal<E | null>;
    set(value: E | null): void;
  } {
    const state = linkedSignal<
      {
        readonly reset: BillingAuthorityResetEpoch<S>;
        readonly denied: boolean;
        readonly recoveryRevision: number;
      },
      { readonly value: E; readonly fromAccountDenial: boolean } | null
    >({
      source: () => {
        const reset = this.resetEpoch();
        const authorityState = reset.scope
          ? this.authority.state(reset.scope.userId, reset.scope.account)
          : null;
        return {
          reset,
          denied: !!authorityState?.denied,
          recoveryRevision: authorityState?.recoveryRevision ?? 0,
        };
      },
      computation: (current, previous) => {
        if (!previous || current.reset !== previous.source.reset) {
          return current.denied ? { value: deniedError, fromAccountDenial: true } : null;
        }
        if (
          current.recoveryRevision !== previous.source.recoveryRevision &&
          !current.denied &&
          previous.value?.fromAccountDenial
        ) {
          return null;
        }
        return previous.value;
      },
    });
    return {
      value: computed(() => state()?.value ?? null),
      set: (value: E | null) => state.set(value === null ? null : { value, fromAccountDenial: false }),
    };
  }

  confirm(scope: BillingAccountScope): void {
    this.authority.confirm(scope.userId, scope.account);
  }

  recordDenial(scope: BillingAccountScope): void {
    this.authority.deny(
      scope.userId,
      scope.account,
      new HttpErrorResponse({
        status: 403,
        error: { code: BILLING_ACCOUNT_ACCESS_DENIED },
      }),
    );
  }
}
