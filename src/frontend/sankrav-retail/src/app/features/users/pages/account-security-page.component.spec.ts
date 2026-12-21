import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { of } from 'rxjs';

import { AuthService } from '../../../core/auth/auth.service';
import { AccountNavigation } from '../../../core/auth/account-navigation';
import { SessionService } from '../services/session.service';
import { AccountSecurityPageComponent } from './account-security-page.component';

describe('AccountSecurityPageComponent', () => {
  const sessions = {
    getMySessions: vi.fn(),
    revokeSession: vi.fn().mockReturnValue(of(void 0)),
    revokeAllSessions: vi.fn().mockReturnValue(of(void 0)),
  };
  function setup() {
    TestBed.configureTestingModule({
      imports: [AccountSecurityPageComponent, TranslocoTestingModule.forRoot({ langs: {} })],
      providers: [
        provideRouter([]),
        { provide: AuthService, useValue: { session: () => ({ user: { email: 'owner@example.com' } }) } },
        { provide: AccountNavigation, useValue: { bootstrap: async () => ({ accountPortal: 'https://account.example' }) } },
        { provide: SessionService, useValue: sessions },
      ],
    });
    const fixture = TestBed.createComponent(AccountSecurityPageComponent);
    fixture.detectChanges();
    return { component: fixture.componentInstance, fixture };
  }
  it('links to central security and does not edit the copied identity', async () => {
    sessions.getMySessions.mockReturnValue(of([]));
    const { fixture } = setup();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('a[href="https://account.example/Account/Devices"]')).toBeTruthy();
    expect(fixture.nativeElement.querySelector('input')).toBeNull();
  });
  it('lists the signed-in devices and ends one of them', () => {
    sessions.getMySessions.mockReturnValue(
      of([
        {
          sessionId: 'other',
          deviceLabel: 'Shop counter',
          userAgent: 'Chrome',
          isCurrent: false,
          lastSeenAt: new Date().toISOString(),
        },
      ]),
    );
    const { component, fixture } = setup();
    expect(fixture.nativeElement.textContent).toContain('Shop counter');
    component.endDevice(component.devices()[0]);
    expect(sessions.revokeSession).toHaveBeenCalledWith('other');
  });
});
