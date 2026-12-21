import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router, convertToParamMap } from '@angular/router';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { afterEach, describe, expect, it, vi } from 'vitest';

import { AccountAccess } from '../../../core/auth/account-access';
import { captureEntry, takeEntry } from '../../../core/auth/account-entry';
import { AccountNavigation } from '../../../core/auth/account-navigation';
import { AuthService } from '../../../core/auth/auth.service';
import { OwnerIntent } from '../../../core/auth/owner-intent';
import { LocalizationService } from '../../../core/i18n/localization.service';
import { LoginPageComponent } from './login-page.component';

const origin = 'https://retail.example.test';
const accountPortal = 'https://account.example.test';
const destination = accountPortal + '/sign-in';

async function setup(path: string, query: Record<string, string>, result?: object, hash = '') {
  const assign = vi.fn();
  vi.stubGlobal('location', { origin, assign, pathname: '/' + path, hash });
  if (hash) captureEntry();
  const account = {
    start: vi.fn().mockResolvedValue(destination),
    bootstrap: vi.fn().mockResolvedValue({ accountPortal }),
    complete: vi.fn().mockResolvedValue({ result }),
    discard: vi.fn(),
  };
  const auth = { applyAuthResult: vi.fn(), isAuthenticated: () => false, session: () => null };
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
    const { page, owner, account } = await setup('login', {});
    owner.pendingKey.mockReturnValue('intent');
    await page.start();
    expect(owner.proceed).toHaveBeenCalledTimes(1);
    expect(account.start).not.toHaveBeenCalled();
  });

  it('requests two-step after a promotion was discovered by token refresh', async () => {
    const { page, account } = await setup('login', {});
    TestBed.inject(AccountAccess).requireMfa.set(true);
    await page.start();
    expect(account.start).toHaveBeenCalledWith('web', null, true);
  });
});
