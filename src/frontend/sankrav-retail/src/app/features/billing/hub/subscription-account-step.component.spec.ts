import { provideHttpClient } from '@angular/common/http';
import type { TestRequest } from '@angular/common/http/testing';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import type { ComponentFixture } from '@angular/core/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslocoTestingModule } from '@jsverse/transloco';

import { AuthService } from '../../../core/auth/auth.service';
import { stubMemoryStorage } from '../billing.test-utils';
import { BillingAccountDraftStore } from '../services/billing-account-draft.store';
import type { BillingAccount } from '../services/billing-account.models';
import { BILLING_ACCOUNT_ENDPOINTS } from '../services/billing-account.service';
import { SubscriptionAccountStepComponent } from './subscription-account-step.component';
import { requiredValue } from '../../../../../tests/helpers/required-value';

// eslint-disable-next-line max-lines-per-function -- Keep Vitest suite registration and shared fixtures scoped together.
describe('SubscriptionAccountStepComponent', () => {
  const url = BILLING_ACCOUNT_ENDPOINTS.accounts;
  const owner = 'user-a';
  const account: BillingAccount = {
    accountId: '4b3a2a46-5f3b-8c1f-9d64-6b0a2b1c3d4e',
    name: 'Acme Billing',
    reference: 'ACC-8M7P-K9V2',
    role: 'Owner',
    createdAt: '2026-11-15T10:00:00+00:00',
  };
  const second: BillingAccount = {
    ...account,
    accountId: '9c1d2e3f-4a5b-8c6d-9e7f-0a1b2c3d4e5f',
    name: 'Bravo',
    reference: 'ACC-7K3M-P9X2',
  };
  const lost = new ProgressEvent('error');

  let http: HttpTestingController;
  let drafts: BillingAccountDraftStore;
  const session = signal<{ user: { id: string } } | null>({ user: { id: owner } });

  function createStep(
    accounts: readonly BillingAccount[] = [],
    options?: { loadFailed?: boolean },
  ): {
    fixture: ComponentFixture<SubscriptionAccountStepComponent>;
    created: BillingAccount[];
    selected: string[];
    reloads: number;
  } {
    const fixture = TestBed.createComponent(SubscriptionAccountStepComponent);
    const created: BillingAccount[] = [];
    const selected: string[] = [];
    const state = { fixture, created, selected, reloads: 0 };
    fixture.componentRef.setInput('accounts', accounts);
    if (options?.loadFailed !== undefined) {
      fixture.componentRef.setInput('loadFailed', options.loadFailed);
    }
    fixture.componentInstance.accountCreated.subscribe((acc) => created.push(acc));
    fixture.componentInstance.accountSelected.subscribe((id) => selected.push(id));
    fixture.componentInstance.reloadRequested.subscribe(() => {
      state.reloads += 1;
    });
    fixture.detectChanges();
    return state;
  }

  function query<T extends Element>(root: HTMLElement, selector: string): T | null {
    return root.querySelector<T>(selector);
  }

  function nameInput(fixture: ComponentFixture<SubscriptionAccountStepComponent>): HTMLInputElement {
    fixture.detectChanges();
    return requiredValue(
      query<HTMLInputElement>(fixture.nativeElement as HTMLElement, '[data-testid="billing-account-name"]'),
    );
  }

  function submit(fixture: ComponentFixture<SubscriptionAccountStepComponent>, name?: string): void {
    const root = fixture.nativeElement as HTMLElement;
    const input = nameInput(fixture);
    if (name !== undefined) {
      input.value = name;
      input.dispatchEvent(new Event('input'));
    }
    requiredValue(query<HTMLFormElement>(root, '[data-testid="billing-account-form"]')).dispatchEvent(
      new Event('submit'),
    );
    fixture.detectChanges();
  }

  function posted(name: string): TestRequest {
    return http.expectOne((req) => req.method === 'POST' && (req.body as { name: string }).name === name);
  }

  beforeEach(() => {
    session.set({ user: { id: owner } });
    stubMemoryStorage();
    TestBed.configureTestingModule({
      imports: [SubscriptionAccountStepComponent, TranslocoTestingModule.forRoot({ langs: {} })],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: AuthService, useValue: { session } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    drafts = TestBed.inject(BillingAccountDraftStore);
  });

  afterEach(() => {
    http.verify();
    vi.unstubAllGlobals();
  });

  it('lists accounts with their roles and emits selection', () => {
    const { fixture, selected } = createStep([account, second]);
    const root = fixture.nativeElement as HTMLElement;
    const rows = root.querySelectorAll('[data-testid="billing-account-row"]');

    expect(rows).toHaveLength(2);
    expect(rows[0].textContent).toContain('Acme Billing');
    expect(rows[0].textContent).toContain('billing.roles.Owner');
    (rows[1] as HTMLElement).click();
    expect(selected).toEqual([second.accountId]);
  });

  it('distinguishes equal account names by reference and selects the clicked account', () => {
    const { fixture, selected } = createStep([
      account,
      { ...second, reference: 'ACC-7K3M-P9X2', name: account.name },
    ]);
    const rows = (fixture.nativeElement as HTMLElement).querySelectorAll('[data-testid="billing-account-row"]');

    expect(rows).toHaveLength(2);
    expect(rows[0].textContent).toContain('ACC-8M7P-K9V2');
    expect(rows[1].textContent).toContain('ACC-7K3M-P9X2');
    (rows[1] as HTMLElement).click();
    expect(selected).toEqual([second.accountId]);
  });

  it('does not send a blank name', () => {
    const { fixture } = createStep();
    submit(fixture, '   ');

    http.expectNone({ method: 'POST', url });
    expect(drafts.load(owner)).toBeNull();
    expect(query(fixture.nativeElement as HTMLElement, '[role="alert"]')?.textContent).toContain(
      'billing.nameInvalid',
    );
  });

  it('offers a reload when the list cannot be read', () => {
    const step = createStep([], { loadFailed: true });
    const root = step.fixture.nativeElement as HTMLElement;

    expect(query(root, '[role="alert"]')?.textContent).toContain('billing.loadFailed');
    requiredValue(query<HTMLButtonElement>(root, '[data-testid="billing-accounts-reload"]')).click();
    expect(step.reloads).toBe(1);
  });

  it('creates explicitly with an operation key frozen before the request and blocks duplicate submits', () => {
    const { fixture, created } = createStep();
    submit(fixture, '  Acme Billing  ');

    const request = http.expectOne({ method: 'POST', url });
    const body = request.request.body as { operationKey: string; name: string };
    expect(body.name).toBe('Acme Billing');
    expect(drafts.load(owner)).toEqual({
      ownerUserId: owner,
      operationKey: body.operationKey,
      name: 'Acme Billing',
    });

    submit(fixture);
    http.expectNone({ method: 'POST', url });

    request.flush(account, { status: 201, statusText: 'Created' });
    fixture.detectChanges();
    expect(created).toEqual([account]);
    expect(drafts.load(owner)).toBeNull();
    expect(query(fixture.nativeElement as HTMLElement, '[role="status"]')?.textContent).toContain(
      'billing.created',
    );
  });

  it('retries an unfinished attempt with the same key and frozen name after transient failure', () => {
    const { fixture, created } = createStep();
    submit(fixture, 'Acme Billing');
    const first = http.expectOne({ method: 'POST', url });
    const key = (first.request.body as { operationKey: string }).operationKey;
    first.flush({ code: 'Billing.DelegationUnavailable' }, { status: 503, statusText: 'Unavailable' });
    fixture.detectChanges();

    const root = fixture.nativeElement as HTMLElement;
    expect(nameInput(fixture).readOnly).toBe(true);
    expect(query(root, '[data-testid="billing-account-pending"]')).not.toBeNull();
    expect(query(root, '[role="alert"]')?.textContent).toContain('billing.pendingRetry');

    submit(fixture, 'Changed name');
    const retry = http.expectOne({ method: 'POST', url });
    expect(retry.request.body).toEqual({ operationKey: key, name: 'Acme Billing' });
    retry.flush(account, { status: 200, statusText: 'OK' });
    fixture.detectChanges();
    expect(created).toEqual([account]);
    expect(drafts.load(owner)).toBeNull();
  });

  it('restores a pending attempt after reload and resubmits it unchanged', () => {
    drafts.save({ ownerUserId: owner, operationKey: 'frozen-key', name: 'Frozen name' });
    const { fixture, created } = createStep();

    expect(nameInput(fixture).value).toBe('Frozen name');
    expect(nameInput(fixture).readOnly).toBe(true);
    submit(fixture);

    const retry = http.expectOne({ method: 'POST', url });
    expect(retry.request.body).toEqual({ operationKey: 'frozen-key', name: 'Frozen name' });
    retry.flush(account, { status: 200, statusText: 'OK' });
    fixture.detectChanges();
    expect(created).toEqual([account]);
  });

  it.each([
    [409, 'Billing.OperationPayloadMismatch', 'billing.payloadMismatch'],
    [403, 'Billing.AccountAccessDenied', 'billing.denied'],
    [400, 'Billing.AccountNameInvalid', 'billing.nameInvalid'],
  ])('clears the frozen draft on a definitive %i answer', (status, code, message) => {
    const { fixture } = createStep();
    submit(fixture, 'Acme Billing');

    http.expectOne({ method: 'POST', url }).flush({ code }, { status, statusText: 'Refused' });
    fixture.detectChanges();

    expect(query(fixture.nativeElement as HTMLElement, '[role="alert"]')?.textContent).toContain(message);
    expect(drafts.load(owner)).toBeNull();
    expect(nameInput(fixture).readOnly).toBe(false);
  });

  it('resets draft state on actor change and ignores the previous actor late creation response', () => {
    const { fixture, created } = createStep();
    submit(fixture, account.name);
    const previousCreation = http.expectOne({ method: 'POST', url });

    session.set({ user: { id: 'user-b' } });
    fixture.detectChanges();
    expect(nameInput(fixture).value).toBe('');

    previousCreation.flush(account, { status: 201, statusText: 'Created' });
    fixture.detectChanges();

    expect(created).toEqual([]);
    expect(drafts.load(owner)).toBeNull();
  });

  it('keeps a second tab unanswered attempt when the first tab succeeds', () => {
    const tabA = createStep();
    const tabB = createStep();
    submit(tabA.fixture, 'Acme Billing');
    submit(tabB.fixture, 'Bravo');
    const keyB = (posted('Bravo').request.body as { operationKey: string }).operationKey;

    posted('Acme Billing').flush(account, { status: 201, statusText: 'Created' });
    http.match((req) => req.method === 'POST').forEach((request) => request.error(lost));
    expect(drafts.list(owner)).toEqual([{ ownerUserId: owner, operationKey: keyB, name: 'Bravo' }]);
    expect(tabA.created).toEqual([account]);

    const reloaded = createStep([account]);
    expect(nameInput(reloaded.fixture).value).toBe('Bravo');
    expect(nameInput(reloaded.fixture).readOnly).toBe(true);
    submit(reloaded.fixture);
    const retry = posted('Bravo');
    expect(retry.request.body).toEqual({ operationKey: keyB, name: 'Bravo' });
    retry.flush(second, { status: 201, statusText: 'Created' });
    reloaded.fixture.detectChanges();
    expect(reloaded.created).toEqual([second]);
    expect(drafts.list(owner)).toEqual([]);
  });

  it('adopts a second tab pending draft when the first tab attempt is refused', () => {
    const tabA = createStep();
    const tabB = createStep();
    submit(tabA.fixture, 'Acme Billing');
    submit(tabB.fixture, 'Bravo');
    const keyB = (posted('Bravo').request.body as { operationKey: string }).operationKey;

    posted('Acme Billing').flush(
      { code: 'Billing.OperationPayloadMismatch' },
      { status: 409, statusText: 'Conflict' },
    );
    http.match((req) => req.method === 'POST').forEach((request) => request.error(lost));

    expect(drafts.list(owner)).toEqual([{ ownerUserId: owner, operationKey: keyB, name: 'Bravo' }]);
    expect(nameInput(tabA.fixture).value).toBe('Bravo');
    expect(nameInput(tabB.fixture).value).toBe('Bravo');
  });

  it('lets a late response from a destroyed component clear only its own draft', () => {
    const left = createStep();
    submit(left.fixture, 'Acme Billing');
    const original = posted('Acme Billing');
    left.fixture.destroy();

    const current = createStep();
    expect(nameInput(current.fixture).value).toBe('Acme Billing');
    submit(current.fixture);
    posted('Acme Billing').flush(account, { status: 200, statusText: 'OK' });

    submit(current.fixture, 'Bravo');
    const bravo = posted('Bravo');
    const keyB = (bravo.request.body as { operationKey: string }).operationKey;

    original.flush(account, { status: 201, statusText: 'Created' });
    expect(drafts.list(owner)).toEqual([{ ownerUserId: owner, operationKey: keyB, name: 'Bravo' }]);
    expect(nameInput(current.fixture).readOnly).toBe(true);

    bravo.flush(second, { status: 201, statusText: 'Created' });
    expect(current.created).toEqual([account, second]);
    expect(drafts.list(owner)).toEqual([]);
  });
});
