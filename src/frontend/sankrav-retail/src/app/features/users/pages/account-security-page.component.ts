import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import {
  IbButtonDirective, IbCardComponent, IbEmptyStateComponent, IbErrorBannerComponent, IbPageHeaderComponent, IbTagComponent,
} from '@sankrav.retail/ui';
import { TranslocoPipe } from '@jsverse/transloco';
import { LucideLogOut, LucideMonitor } from '@lucide/angular';
import { finalize } from 'rxjs';
import type { DeviceSession } from '../../../core/auth/auth.models';
import { AuthService } from '../../../core/auth/auth.service';
import { AccountNavigation } from '../../../core/auth/account-navigation';
import { SessionService } from '../services/session.service';

@Component({
  selector: 'app-account-security-page',
  imports: [
    DatePipe, RouterLink, TranslocoPipe, IbButtonDirective, IbCardComponent, IbEmptyStateComponent, IbErrorBannerComponent,
    IbPageHeaderComponent, IbTagComponent, LucideLogOut, LucideMonitor,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './account-security-page.component.html',
  styleUrl: './account-security-page.component.scss',
})
export class AccountSecurityPageComponent {
  readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly sessions = inject(SessionService);
  private readonly destroyRef = inject(DestroyRef);
  readonly devices = signal<readonly DeviceSession[]>([]);
  readonly devicesBusy = signal(false);
  readonly confirmingEndAll = signal(false);
  readonly error = signal('');
  readonly emptyDevicesIcon = LucideMonitor.icon;
  readonly portal = signal('');

  constructor() {
    this.loadDevices();
    void inject(AccountNavigation).bootstrap()
      .then(({ accountPortal }) => this.portal.set(new URL(accountPortal).origin))
      .catch(() => this.error.set('account.unavailable'));
  }

  loadDevices(): void {
    this.devicesBusy.set(true);
    this.sessions
      .getMySessions()
      .pipe(
        finalize(() => this.devicesBusy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (devices) => this.devices.set(devices),
        error: () => this.error.set('identity.tryAgain'),
      });
  }

  endDevice(device: DeviceSession): void {
    if (this.devicesBusy()) {
      return;
    }
    this.devicesBusy.set(true);
    this.error.set('');
    this.sessions
      .revokeSession(device.sessionId)
      .pipe(
        finalize(() => this.devicesBusy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: () => (device.isCurrent ? this.signOutHere() : this.loadDevices()),
        error: () => this.error.set('identity.tryAgain'),
      });
  }

  askEndAllDevices(): void {
    if (!this.devicesBusy()) {
      this.confirmingEndAll.set(true);
    }
  }

  cancelEndAllDevices(): void {
    if (!this.devicesBusy()) {
      this.confirmingEndAll.set(false);
    }
  }

  endAllDevices(): void {
    if (this.devicesBusy()) {
      return;
    }
    this.confirmingEndAll.set(false);
    this.devicesBusy.set(true);
    this.error.set('');
    this.sessions
      .revokeAllSessions()
      .pipe(
        finalize(() => this.devicesBusy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: () => this.signOutHere(),
        error: () => this.error.set('identity.tryAgain'),
      });
  }

  private signOutHere(): void {
    this.auth.clearSession();
    void this.router.navigateByUrl('/login');
  }

}
