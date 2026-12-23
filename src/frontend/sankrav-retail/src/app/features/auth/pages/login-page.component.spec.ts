import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router, convertToParamMap } from '@angular/router';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { afterEach, describe, expect, it, vi } from 'vitest';

import type { JoinedShop } from '../../../core/auth/account-attempt';
import { AccountAccess } from '../../../core/auth/account-access';
import { captureEntry, takeEntry } from '../../../core/auth/account-entry';
import { AccountNavigation } from '../../../core/auth/account-navigation';
import { AuthService } from '../../../core/auth/auth.service';
import { hasCoverageShare, rememberCoverageShare } from '../../../core/auth/pending-coverage-share';
import { OwnerIntent } from '../../../core/auth/owner-intent';
import { LocalizationService } from '../../../core/i18n/localization.service';
import { LoginPageComponent } from './login-page.component';

const origin = 'https://retail.example.test';
const accountPortal = 'https://account.example.test';
const destination = accountPortal + '/sign-in';

async function setup(
  path: string,
  query: Record<string, string>,
  result?: object,
  hash = '',
  signedOut = false,
  continuation?: { joined?: JoinedShop; reopenInvitation?: boolean },
) {
  const assign = vi.fn();
  vi.stubGlobal('location', { origin, assign, pathname: '/' + path, hash });
  if (hash) captureEntry();
  const account = {
    start: vi.fn().mockResolvedValue(destination),
    bootstrap: vi.fn().mockResolvedValue({ accountPortal }),
    complete: vi.fn().mockResolvedValue({
      result,
      firstShopUserId: result && 'outcome' in result && result.outcome === 'second-factor-needed' && 'userId' in result
        ? result.userId : undefined,
      ...continuation,
    }),
    discard: vi.fn(),
    signedOut: () => signedOut,
  };
  let session: { ownerVerified: boolean; shops: unknown[] } | null = null;
  const auth = {
    applyAuthResult: vi.fn(value => { session = value; }),
    isAuthenticated: () => !!session,
    session: () => session,
    needsShopSetup: () => session?.shops.length === 0,
  };
  const owner = { authorize: vi.fn(), busy: () => false, failed: () => false, pendingKey: vi.fn(), proceed: vi.fn() };
  const router = { navigateByUrl: vi.fn() };
  const snapshot = { routeConfig: { path }, queryParamMap: convertToParamMap(query) };
  TestBed.configureTestingModule({
    imports: [LoginPageComponent, TranslocoTestingModule.forRoot({ langs: {} })],
    providers: [
      { provide: ActivatedRoute, useValue: { snapshot } },
      { provide: Router, useValue: router },
      { provide: AccountNavigation, useValue: account },
      { provide: AuthService, useValue: auth },
      { provide: OwnerIntent, useValue: owner },
      { provide: LocalizationService, useValue: { currentLanguage: () => 'en-IN', supportedLanguages: ['en-IN'] } },
    ],
  });
  const fixture = TestBed.createComponent(LoginPageComponent);
  fixture.detectChanges();
  if (query['complete']) await vi.waitFor(() => expect(fixture.componentInstance.busy()).toBe(false));
  await fixture.whenStable();
  fixture.detectChanges();
  return { page: fixture.componentInstance, element: fixture.nativeElement as HTMLElement, auth, account, router, assign, owner };
}

afterEach(() => {
  TestBed.resetTestingModule();
  vi.unstubAllGlobals();
  history.replaceState(null, '', '/');
});

describe('Retail Account entry', () => {
  it('starts sign-in on opening Retail and stays signed out after explicit logout', async () => {
    const { account, assign } = await setup('login', {});
    expect(account.start).toHaveBeenCalledExactlyOnceWith('web', null, false);
    expect(assign).toHaveBeenCalledWith(destination);
    TestBed.resetTestingModule();
    const signedOut = await setup('login', {}, undefined, '', true);
    expect(signedOut.account.start).not.toHaveBeenCalled();
  });

  it('returns a shopless billing recipient to their link without starting Owner setup', async () => {
    const shared = '/billing/share/account/11111111-1111-4111-8111-111111111111';
    rememberCoverageShare(shared);
    const session = { user: { id: 'user' }, ownerVerified: false, shops: [] };
    const { router, account } = await setup('login', { complete: '1' }, { outcome: 'signed-in', session });
    expect(account.start).not.toHaveBeenCalled();
    expect(router.navigateByUrl).toHaveBeenCalledWith(shared, { replaceUrl: true });
  });

  it('starts guided onboarding without installing or broadcasting a password-only session', async () => {
    const result = { outcome: 'second-factor-needed', userId: 'user' };
    const { account, auth, router, assign } = await setup('login', { complete: '1' }, result);
    expect(auth.applyAuthResult).not.toHaveBeenCalled();
    expect(account.start).toHaveBeenCalledExactlyOnceWith('web', null, true, { firstShopUserId: 'user' });
    expect(assign).toHaveBeenCalledWith(destination);
    expect(router.navigateByUrl).not.toHaveBeenCalled();
  });

  it.each([
    [false, [{ role: 'Staff' }]],
    [true, []],
  ] as const)('routes verified owners or staff, verified=%s shops=%j', async (ownerVerified, shops) => {
    const session = { user: { id: 'user' }, ownerVerified, shops };
    const { account, router } = await setup('login', { complete: '1' }, { outcome: 'signed-in', session });
    expect(account.start).not.toHaveBeenCalled();
    expect(router.navigateByUrl).toHaveBeenCalledWith('/', { replaceUrl: true });
  });
});

describe('Retail invitations', () => {
  const joined = { userId: 'user', shopId: 'shop' };

  it('starts an ordinary sign-in for the joined shop without applying any session', async () => {
    const result = { outcome: 'joined', ...joined };
    const { auth, account, assign, router } = await setup('login', { complete: '1' }, result);
    expect(auth.applyAuthResult).not.toHaveBeenCalled();
    expect(account.start).toHaveBeenCalledExactlyOnceWith('web', null, false, { joined });
    expect(assign).toHaveBeenCalledWith(destination);
    expect(router.navigateByUrl).not.toHaveBeenCalled();
  });

  it('consumes a pending coverage share only after the follow-up sign-in succeeds', async () => {
    const shared = '/billing/share/shop/11111111-1111-4111-8111-111111111111';
    rememberCoverageShare(shared);
    const invitation = await setup('login', { complete: '1' }, { outcome: 'joined', ...joined });
    expect(invitation.router.navigateByUrl).not.toHaveBeenCalled();
    expect(hasCoverageShare()).toBe(true);

    TestBed.resetTestingModule();
    const session = { user: { id: joined.userId }, activeShopId: joined.shopId, shops: [{ shopId: joined.shopId }] };
    const signedIn = await setup('login', { complete: '1' }, { outcome: 'signed-in', session }, '', false, { joined });
    expect(signedIn.auth.applyAuthResult).toHaveBeenCalledWith(session);
    expect(signedIn.router.navigateByUrl).toHaveBeenCalledWith(shared, { replaceUrl: true });
    expect(hasCoverageShare()).toBe(false);
  });

  it('keeps the joined shop through an owner step-up on the subsequent sign-in', async () => {
    const result = { outcome: 'second-factor-needed' };
    const { account, page } = await setup('login', { complete: '1' }, result, '', false, { joined });
    await page.start();
    expect(account.start).toHaveBeenCalledExactlyOnceWith('web', null, true, { joined });
  });

  it('provides enrollment and reopen guidance instead of retrying an invitation as an ordinary sign-in', async () => {
    const result = { outcome: 'second-factor-needed' };
    const { element, account, page } = await setup('login', { complete: '1' }, result, '', false, { reopenInvitation: true });
    expect(page.details()).toBe(accountPortal + '/Account/Security');
    expect(element.querySelector('.ib-auth-body button')).toBeNull();
    expect(account.start).not.toHaveBeenCalled();
  });
});

describe('Retail Account callbacks', () => {
  it('sends a join handoff only once and never renders or stores it', async () => {
    const { account, element, assign } = await setup('join', {}, undefined, '#join-handoff');
    expect(account.start).toHaveBeenCalledExactlyOnceWith('join', 'join-handoff', false);
    expect(assign).toHaveBeenCalledWith(destination);
    expect(takeEntry()).toBeNull();
    expect(element.innerHTML).not.toContain('join-handoff');
    expect(JSON.stringify(sessionStorage)).not.toContain('join-handoff');
  });

  it.each(['access-denied', 'email-needed', 'second-factor-needed', 'restart', 'unavailable'])(
    'renders a safe %s outcome without installing credentials or starting a new attempt', async (outcome) => {
      const { page, account, auth, element } = await setup('login', { complete: '1' }, { outcome });
      expect(page.outcome()).toBe(outcome);
      expect(element.querySelector('[role=alert]')).toBeTruthy();
      expect(element.querySelector('input')).toBeNull();
      expect(auth.applyAuthResult).not.toHaveBeenCalled();
      expect(account.start).not.toHaveBeenCalled();
      if (outcome === 'second-factor-needed') {
        await page.start();
        expect(account.start).toHaveBeenCalledWith('web', null, true);
      }
    },
  );

  it('offers the verified return without installing a browser session', async () => {
    const returnUrl = origin + '/app-return/ios#' + 'x'.repeat(43);
    const { page, auth } = await setup('login', { complete: '1' }, { outcome: 'app-return', returnUrl });
    expect(page.returnUrl()).toBe(returnUrl);
    expect(auth.applyAuthResult).not.toHaveBeenCalled();
  });

  it('rejects an app return on another origin', async () => {
    const returnUrl = 'https://other.test/app-return/android#' + 'x'.repeat(43);
    const { assign, page, auth } = await setup('login', { complete: '1' }, { outcome: 'app-return', returnUrl });
    expect(page.returnUrl()).toBe('');
    expect(assign).not.toHaveBeenCalled();
    expect(auth.applyAuthResult).not.toHaveBeenCalled();
  });

  it('retries a pending owner intent from login after the previous session was cleared', async () => {
    const { page, owner, account } = await setup('login', {}, undefined, '', true);
    owner.pendingKey.mockReturnValue('intent');
    await page.start();
    expect(owner.proceed).toHaveBeenCalledTimes(1);
    expect(account.start).not.toHaveBeenCalled();
  });

  it('requests two-step after a promotion was discovered by token refresh', async () => {
    const { page, account } = await setup('login', {}, undefined, '', true);
    TestBed.inject(AccountAccess).requireMfa.set(true);
    await page.start();
    expect(account.start).toHaveBeenCalledWith('web', null, true);
  });
});
