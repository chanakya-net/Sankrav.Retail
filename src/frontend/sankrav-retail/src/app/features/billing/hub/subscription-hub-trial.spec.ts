import { provideHttpClient } from '@angular/common/http';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router, convertToParamMap, provideRouter } from '@angular/router';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { EMPTY, Subject, of } from 'rxjs';
import { afterEach, describe, expect, it, vi } from 'vitest';

import en from '../../../../../public/assets/i18n/en-IN.json';
import { requiredValue } from '../../../../../tests/helpers/required-value';
import { AuthService } from '../../../core/auth/auth.service';
import { ShopContextService } from '../../../core/context/shop-context.service';
import { LocalizationService } from '../../../core/i18n/localization.service';
import { stubMemoryStorage } from '../billing.test-utils';
import { BillingPlansService } from '../plans/billing-plans.service';
import type { BillingAccount } from '../services/billing-account.models';
import { BillingAccountService } from '../services/billing-account.service';
import { BillingRealtime, type BillingInvalidation } from '../services/billing-realtime.service';
import { ShopSubscriptionCueService } from '../status/shop-subscription-cue.service';
import type { ShopSubscriptionStatus, SubscriptionTermStatus } from '../status/subscription-status.models';
import { SubscriptionStatusService } from '../status/subscription-status.service';
import { ShopTrialDrafts } from '../trial/shop-trial-drafts';
import {
  ShopTrialService,
  type TrialAcceptance,
  type TrialOperation,
  type TrialPreview,
} from '../trial/shop-trial.service';
import { SubscriptionHubPageComponent } from './subscription-hub-page.component';

const shopA = '11111111-1111-4111-8111-111111111111';
const accountA = '33333333-3333-4333-8333-333333333333';

const trialTerm: SubscriptionTermStatus = {
  termId: '44444444-4444-4444-8444-444444444444',
  state: 'Active',
  evidenceState: 'Complete',
  basis: 'Trial',
  billingPeriod: null,
  timeZone: 'Asia/Kolkata',
  startsAt: '2026-12-01T03:15:55.115983Z',
  paidThrough: '2026-12-15T03:15:55.115983Z',
  graceEndsAt: null,
  accessEndsAt: '2026-12-15T03:15:55.115983Z',
  nextDeadline: '2026-12-15T03:15:55.115983Z',
  nextPeriodEndsAt: null,
  coverageMode: 'Independent',
  purchasedCapacity: 1,
  memberAllowance: 2,
  sourceReference: null,
  developmentFixture: false,
  commercial: null,
};

const sampleAccount: BillingAccount = {
  accountId: accountA,
  name: 'Sharma Traders',
  reference: 'ACC-8M7P-K9V2',
  role: 'Owner',
  createdAt: '2026-12-01T00:00:00Z',
};

function statusFixture(overrides: Partial<ShopSubscriptionStatus> = {}): ShopSubscriptionStatus {
  return {
    schemaVersion: 1,
    shopId: shopA,
    evaluatedAt: '2026-12-01T06:46:00Z',
    state: 'Active',
    term: trialTerm,
    accountId: accountA,
    observeOnly: true,
    entitlementSynchronization: 'NotAvailable',
    paymentVerification: 'NotAvailable',
    ...overrides,
  };
}

function trialPreviewFixture(): TrialPreview {
  return {
    shopId: shopA,
    policy: {
      policyId: '55555555-5555-4555-8555-555555555555',
      policyRevision: 1,
      termsVersion: '2026-12-01',
      memberCap: 3,
      accountTrialCap: 3,
      developmentFixture: false,
    },
    eligible: true,
    reason: null,
    prospectiveEnd: '2026-12-15T03:15:55.115983Z',
    activeMembers: 1,
  };
}

function trialOperationFixture(
  operationKey: string,
  status: TrialOperation['status'],
  reason: string | null = null,
): TrialOperation {
  return {
    operationKey,
    status,
    reason,
    acceptedAt: '2026-12-01T03:15:55.115983Z',
    endsAt: '2026-12-15T03:15:55.115983Z',
  };
}

function setup(options: {
  shopStatusProvider: () => ShopSubscriptionStatus;
  trialAcceptProvider?: (body: TrialAcceptance) => TrialOperation;
  trialRecoverProvider?: (operationKey: string) => TrialOperation;
  realtime$?: Subject<BillingInvalidation>;
}) {
  stubMemoryStorage();
  const session = signal({
    user: { id: 'u1' },
    activeShopId: shopA,
    shops: [{ shopId: shopA, shopName: 'Sharma Kirana Store', role: 'Owner' as const, isDefault: true, lastUsedAt: null }],
  });
  const shopStatusSpy = vi.fn(() => of(options.shopStatusProvider()));
  const previewTrialSpy = vi.fn(() => of(trialPreviewFixture()));
  const acceptTrialSpy = vi.fn((_owner: unknown, body: TrialAcceptance) =>
    options.trialAcceptProvider ? of(options.trialAcceptProvider(body)) : EMPTY,
  );
  const recoverTrialSpy = vi.fn((_owner: unknown, operationKey: string) =>
    options.trialRecoverProvider ? of(options.trialRecoverProvider(operationKey)) : EMPTY,
  );

  TestBed.configureTestingModule({
    imports: [
      SubscriptionHubPageComponent,
      TranslocoTestingModule.forRoot({
        langs: { 'en-IN': en },
        translocoConfig: { availableLangs: ['en-IN'], defaultLang: 'en-IN' },
        preloadLangs: true,
      }),
    ],
    providers: [
      provideRouter([]),
      provideHttpClient(),
      {
        provide: ActivatedRoute,
        useValue: {
          snapshot: { queryParamMap: convertToParamMap({ tab: 'plans' }) },
          queryParamMap: of(convertToParamMap({ tab: 'plans' })),
        },
      },
      { provide: LocalizationService, useValue: { currentLanguage: signal('en-IN') } },
      { provide: AuthService, useValue: { session } },
      { provide: BillingAccountService, useValue: { list: () => of([sampleAccount]) } },
      { provide: BillingRealtime, useValue: { watch: () => options.realtime$ ?? EMPTY } },
      { provide: BillingPlansService, useValue: { list: () => of({ items: [], nextCursor: null }) } },
      {
        provide: ShopTrialService,
        useValue: { preview: previewTrialSpy, accept: acceptTrialSpy, recover: recoverTrialSpy },
      },
      { provide: ShopSubscriptionCueService, useValue: { syncFromStatus: vi.fn() } },
      { provide: SubscriptionStatusService, useValue: { shop: shopStatusSpy, tradingAuthority: () => EMPTY } },
    ],
  });

  TestBed.inject(ShopContextService).initialize({ userId: 'u1', shopId: shopA });
  const navigateSpy = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
  const fixture = TestBed.createComponent(SubscriptionHubPageComponent);
  fixture.detectChanges();
  fixture.detectChanges();
  return {
    fixture,
    page: fixture.nativeElement as HTMLElement,
    shopStatusSpy,
    acceptTrialSpy,
    recoverTrialSpy,
    navigateSpy,
  };
}

function submitTrial(fixture: ReturnType<typeof setup>['fixture'], page: HTMLElement): void {
  const checkbox = requiredValue(page.querySelector<HTMLInputElement>('[data-testid="hub-trial-terms-check"]'));
  checkbox.checked = true;
  checkbox.dispatchEvent(new Event('change'));
  fixture.detectChanges();

  requiredValue(page.querySelector<HTMLButtonElement>('[data-testid="hub-start-trial-btn"]')).click();
  fixture.detectChanges();
}

function expectMovedToStatusStep(page: HTMLElement, navigateSpy: ReturnType<typeof vi.spyOn>): void {
  expect(page.querySelector('[data-testid="hub-tab-status"]')?.getAttribute('aria-selected')).toBe('true');
  expect(page.querySelector('[data-testid="what-happens-next"]')).not.toBeNull();
  expect(navigateSpy).toHaveBeenCalledWith(
    [],
    expect.objectContaining({ queryParams: { tab: 'status' }, replaceUrl: true }),
  );
  expect(TestBed.inject(ShopTrialDrafts).read({ userId: 'u1', shopId: shopA })).toBeNull();
}

describe('SubscriptionHubPageComponent trial activation handoff', () => {
  afterEach(() => {
    vi.useRealTimers();
    vi.unstubAllGlobals();
    TestBed.resetTestingModule();
  });

  it('verifies the operation key via recover and moves to Step 4 when realtime status turns active before polling', () => {
    vi.useFakeTimers();
    let trialActive = false;
    const realtime$ = new Subject<BillingInvalidation>();

    const { fixture, page, acceptTrialSpy, recoverTrialSpy, navigateSpy } = setup({
      realtime$,
      shopStatusProvider: () =>
        trialActive
          ? statusFixture()
          : statusFixture({ state: 'PendingActivation', term: null, accountId: accountA }),
      trialAcceptProvider: (body) => trialOperationFixture(body.operationKey, 'Pending'),
      trialRecoverProvider: (operationKey) => trialOperationFixture(operationKey, 'Applied'),
    });

    submitTrial(fixture, page);
    expect(acceptTrialSpy).toHaveBeenCalledTimes(1);
    expect(recoverTrialSpy).not.toHaveBeenCalled();

    trialActive = true;
    realtime$.next({ catalogue: false, account: true });
    fixture.detectChanges();
    fixture.detectChanges();

    expect(recoverTrialSpy).toHaveBeenCalledTimes(1);
    expectMovedToStatusStep(page, navigateSpy);
  });

  it('moves to Step 4 and reloads status when trial polling observes Applied before realtime arrives', () => {
    vi.useFakeTimers();
    let trialActive = false;

    const { fixture, page, acceptTrialSpy, recoverTrialSpy, shopStatusSpy, navigateSpy } = setup({
      shopStatusProvider: () =>
        trialActive
          ? statusFixture()
          : statusFixture({ state: 'PendingActivation', term: null, accountId: accountA }),
      trialAcceptProvider: (body) => trialOperationFixture(body.operationKey, 'Pending'),
      trialRecoverProvider: (operationKey) => {
        trialActive = true;
        return trialOperationFixture(operationKey, 'Applied');
      },
    });

    const initialStatusCalls = shopStatusSpy.mock.calls.length;
    submitTrial(fixture, page);
    expect(acceptTrialSpy).toHaveBeenCalledTimes(1);

    vi.advanceTimersByTime(1500);
    fixture.detectChanges();
    fixture.detectChanges();

    expect(recoverTrialSpy).toHaveBeenCalledTimes(1);
    expect(shopStatusSpy.mock.calls.length).toBeGreaterThan(initialStatusCalls);
    expectMovedToStatusStep(page, navigateSpy);
  });

  it('stays on Step 3 when an owner with an active trial opens Trial & plans to upgrade', () => {
    const { page, navigateSpy, recoverTrialSpy } = setup({
      shopStatusProvider: () => statusFixture(),
    });

    expect(page.querySelector('[data-testid="hub-tab-plans"]')?.getAttribute('aria-selected')).toBe('true');
    expect(page.querySelector('[data-testid="what-happens-next"]')).toBeNull();
    expect(navigateSpy).not.toHaveBeenCalled();
    expect(recoverTrialSpy).not.toHaveBeenCalled();
  });
});

function setupPendingRealtime(trialRecoverProvider: (operationKey: string) => TrialOperation) {
  let trialActive = false;
  let submittedKey = '';
  const realtime$ = new Subject<BillingInvalidation>();
  const ctx = setup({
    realtime$,
    shopStatusProvider: () =>
      trialActive
        ? statusFixture()
        : statusFixture({ state: 'PendingActivation', term: null, accountId: accountA }),
    trialAcceptProvider: (body) => {
      submittedKey = body.operationKey;
      return trialOperationFixture(body.operationKey, 'Pending');
    },
    trialRecoverProvider,
  });
  submitTrial(ctx.fixture, ctx.page);
  return {
    ...ctx,
    submittedKey: () => submittedKey,
    emitActiveStatus: () => {
      trialActive = true;
      realtime$.next({ catalogue: false, account: true });
      ctx.fixture.detectChanges();
      ctx.fixture.detectChanges();
    },
  };
}

describe('SubscriptionHubPageComponent trial operation safety and storage failures', () => {
  afterEach(() => {
    vi.useRealTimers();
    vi.unstubAllGlobals();
    TestBed.resetTestingModule();
  });

  it('does not clear a pending draft when an existing trial belongs to a different operation', () => {
    vi.useFakeTimers();
    const { page, recoverTrialSpy, navigateSpy, submittedKey, emitActiveStatus } = setupPendingRealtime(
      () => trialOperationFixture('99999999-9999-4999-8999-999999999999', 'Applied'),
    );

    emitActiveStatus();

    expect(recoverTrialSpy).toHaveBeenCalledWith(expect.objectContaining({ shopId: shopA }), submittedKey());
    expect(page.querySelector('[data-testid="hub-tab-plans"]')?.getAttribute('aria-selected')).toBe('true');
    expect(navigateSpy).not.toHaveBeenCalled();
    expect(TestBed.inject(ShopTrialDrafts).read({ userId: 'u1', shopId: shopA })?.operationKey).toBe(submittedKey());
    expect(page.querySelector('[role="alert"]')).not.toBeNull();
  });

  it('does not advance when observed active trial belongs to another operation and this operation needs review', () => {
    vi.useFakeTimers();
    const { page, navigateSpy, emitActiveStatus } = setupPendingRealtime((operationKey) =>
      trialOperationFixture(operationKey, 'NeedsReview', 'TrialAlreadyUsed'),
    );

    emitActiveStatus();

    expect(page.querySelector('[data-testid="hub-tab-plans"]')?.getAttribute('aria-selected')).toBe('true');
    expect(navigateSpy).not.toHaveBeenCalled();
    expect(page.querySelector('[data-testid="hub-trial-operation"]')).not.toBeNull();
    expect(TestBed.inject(ShopTrialDrafts).read({ userId: 'u1', shopId: shopA })).toBeNull();
  });

  it('surfaces storage cleanup failures explicitly instead of silently dropping the draft or advancing', () => {
    vi.useFakeTimers();
    const { page, navigateSpy, submittedKey, emitActiveStatus } = setupPendingRealtime((operationKey) =>
      trialOperationFixture(operationKey, 'Applied'),
    );
    const drafts = TestBed.inject(ShopTrialDrafts);
    vi.spyOn(drafts, 'settle').mockImplementation(() => {
      throw new Error('Storage unavailable');
    });

    emitActiveStatus();

    expect(page.querySelector('[data-testid="hub-tab-plans"]')?.getAttribute('aria-selected')).toBe('true');
    expect(navigateSpy).not.toHaveBeenCalled();
    expect(page.querySelector('[role="alert"]')?.textContent?.trim()).toBe(en.billing.trial.storageUnavailable);
    expect(drafts.read({ userId: 'u1', shopId: shopA })?.operationKey).toBe(submittedKey());
  });
});
