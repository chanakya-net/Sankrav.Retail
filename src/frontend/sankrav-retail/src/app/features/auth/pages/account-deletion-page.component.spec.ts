import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { Subject } from 'rxjs';

import { AuthService } from '../../../core/auth/auth.service';
import { IdentityFlowService } from '../../../core/auth/identity-flow.service';
import { AccountDeletionPageComponent } from './account-deletion-page.component';

function setup() {
  const result = new Subject<void>();
  const session = signal({ user: { id: 'owner' }, sessionId: 'original' });
  const auth = {
    session,
    isAuthenticated: signal(true),
    requestAccountDeletion: vi.fn(() => result),
  };
  TestBed.configureTestingModule({
    imports: [AccountDeletionPageComponent, TranslocoTestingModule.forRoot({ langs: {}, preloadLangs: true })],
    providers: [provideRouter([]), { provide: AuthService, useValue: auth }],
  });
  const component = TestBed.createComponent(AccountDeletionPageComponent).componentInstance;
  return { component, auth, result, flow: TestBed.inject(IdentityFlowService) };
}

describe('Identity deletion requests', () => {
  afterEach(() => sessionStorage.clear());

  it('does not submit from a link, while signed out, or before confirmation', () => {
    const { component, auth, flow } = setup();
    flow.returnToDeletionAfterSignIn();
    expect(flow.afterSignIn()).toBe('/account-deletion');
    expect(flow.afterSignIn()).toBe('/');
    component.confirm();
    auth.isAuthenticated.set(false);
    component.state.set('confirm');
    component.confirm();
    expect(auth.requestAccountDeletion).not.toHaveBeenCalled();
  });

  it('accepts a single confirmed request and reports only its receipt', () => {
    const { component, auth, result } = setup();
    component.state.set('confirm');
    component.confirm();
    component.confirm();
    expect(auth.requestAccountDeletion).toHaveBeenCalledTimes(1);
    result.next();
    expect(component.state()).toBe('requested');
  });

  it('drops a pending confirmation or late receipt when the session changes', () => {
    const { component, auth, result } = setup();
    component.state.set('confirm');
    auth.session.set({ user: { id: 'owner' }, sessionId: 'new' });
    component.confirm();
    expect(auth.requestAccountDeletion).not.toHaveBeenCalled();
    component.state.set('confirm');
    component.confirm();
    auth.session.set({ user: { id: 'other' }, sessionId: 'other' });
    result.next();
    expect(component.state()).toBe('ready');
  });

  it('keeps failed requests out of the success state and requires fresh confirmation', () => {
    const { component, auth, result } = setup();
    component.state.set('confirm');
    component.confirm();
    result.error(new Error('fixture'));
    expect(component.state()).toBe('failed');
    component.confirm();
    expect(auth.requestAccountDeletion).toHaveBeenCalledTimes(1);
  });
});
