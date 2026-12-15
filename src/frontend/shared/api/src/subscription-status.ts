import type { EntitlementSynchronization } from './entitlement-synchronization';

export type SubscriptionEvidenceState = 'Complete' | 'Incomplete' | 'NeedsReview';
export type SubscriptionCoverageMode = 'Independent' | 'Grouped';

export interface SubscriptionCommercial {
  readonly pricePaise: number | null;
  readonly currency: string | null;
  readonly planVersionId: string | null;
}

export interface CancellationSummary {
  readonly changeId: string;
  readonly version: number;
  readonly effectiveAt: string;
  readonly policyVersion: string;
}

export interface CoveredShopSummary {
  readonly shopId: string;
  readonly shopName: string;
  readonly synchronization?: EntitlementSynchronization | null;
}

export interface SubscriptionTermStatusBase<TState extends string = string> {
  readonly termId: string;
  readonly state: TState;
  readonly evidenceState: SubscriptionEvidenceState;
  readonly basis: string | null;
  readonly billingPeriod: string | null;
  readonly timeZone: string;
  readonly startsAt: string;
  readonly paidThrough: string;
  readonly graceEndsAt: string | null;
  readonly accessEndsAt: string | null;
  readonly nextDeadline: string | null;
  readonly nextPeriodEndsAt: string | null;
  readonly coverageMode: SubscriptionCoverageMode;
  readonly purchasedCapacity: number;
  readonly memberAllowance: number | null;
  readonly sourceReference: string | null;
  readonly developmentFixture: boolean;
  readonly commercial: SubscriptionCommercial | null;
  readonly cancellation?: CancellationSummary;
}
