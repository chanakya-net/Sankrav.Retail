import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { TranslocoPipe } from '@jsverse/transloco';
import { IbButtonDirective } from '@sankrav.retail/ui';

import { AccountAccess } from '../../../core/auth/account-access';
import type { JoinedShop } from '../../../core/auth/account-attempt';
import { takeEntry } from '../../../core/auth/account-entry';
import { AccountNavigation, type Refusal, appLink } from '../../../core/auth/account-navigation';
import { AuthService } from '../../../core/auth/auth.service';
import { OwnerIntent } from '../../../core/auth/owner-intent';
import { takeCoverageShare } from '../../../core/auth/pending-coverage-share';
import { AuthPageShellComponent } from '../components/auth-page-shell.component';

@Component({
  selector: 'app-login-page',
  imports: [AuthPageShellComponent, IbButtonDirective, TranslocoPipe],
  templateUrl: './login-page.component.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LoginPageComponent {
  private readonly route = inject(ActivatedRoute).snapshot;
  private readonly router = inject(Router);
  private readonly account = inject(AccountNavigation);
  private readonly auth = inject(AuthService);
  readonly owner = inject(OwnerIntent);
  private readonly access = inject(AccountAccess);
  private readonly destroy = inject(DestroyRef);
  private readonly path = this.route.routeConfig?.path;
  readonly deletion = this.path === 'account-deletion';
  readonly fallback = this.path === 'app-return/:channel';
  private joined?: JoinedShop;
  readonly reopenInvitation = signal(false);
  readonly busy = signal(false);
  readonly outcome = signal<Refusal | null>(null);
  readonly details = signal('');
  readonly returnUrl = signal('');
  readonly heading = computed(() => {
    if (this.deletion) return 'identity.requestDeletion';
    if (this.fallback || this.returnUrl()) return 'account.openApp';
    if (this.path === 'join') return 'account.join';
    return 'shell.appName';
  });

  constructor() {
    const params = this.route.queryParamMap;
    if (this.deletion) {
      void this.portal('/Account');
    } else if (this.path === 'join' || this.path === 'app-sign-in') {
      const entry = takeEntry();
      if (entry) void this.start(this.path === 'join' ? 'join' : 'app', entry);
      else this.outcome.set('restart');
    } else if (this.path === 'login' && params.has('error')) {
      void this.account.discard();
      this.handleFailure(params.get('error'));
    } else if (this.path === 'login' && params.get('complete') === '1') {
      void this.complete();
    } else if (this.path === 'login') {
      this.enterLogin();
    }
  }

  private enterLogin(): void {
    if (this.owner.pendingKey() || this.access.requireMfa()) {
      this.outcome.set('second-factor-needed');
    } else if (this.auth.isAuthenticated() && this.needsOwnerSetup()) {
      void this.start();
    } else if (this.auth.isAuthenticated()) {
      void this.router.navigateByUrl(takeCoverageShare() ?? '/');
    } else if (!this.account.signedOut()) {
      void this.start();
    }
  }

  private needsOwnerSetup(): boolean {
    return this.auth.session()?.ownerVerified === false && this.auth.needsShopSetup();
  }

  private handleFailure(error: string | null): void {
    if (error === 'mfa_enrollment') void this.refused('second-factor-needed');
    else if (error === 'contact_required') void this.refused('email-needed');
    else this.outcome.set(error === 'unavailable' ? 'unavailable' : 'restart');
  }

  async start(mode: 'web' | 'join' | 'app' = 'web', entry: string | null = null): Promise<void> {
    if (this.busy() || this.owner.busy()) return;
    if (mode === 'web' && !this.joined && this.owner.pendingKey()) {
      await this.owner.proceed();
      return;
    }
    this.busy.set(true);
    try {
      const requireMfa = this.outcome() === 'second-factor-needed' || (mode === 'web' &&
        !this.joined && (this.access.requireMfa() || this.needsOwnerSetup()));
      const url = this.joined
        ? await this.account.start('web', null, requireMfa, { joined: this.joined })
        : await this.account.start(mode, entry, requireMfa);
      if (!this.destroy.destroyed) location.assign(url);
    } catch {
      this.outcome.set('unavailable');
      this.busy.set(false);
    }
  }

  private async complete(): Promise<void> {
    this.busy.set(true);
    history.replaceState(null, '', '/login');
    try {
      const { result, ownerKey, firstShopUserId, joined, reopenInvitation } = await this.account.complete();
      if (this.destroy.destroyed) return;
      this.joined = joined;
      if (result.outcome === 'joined') {
        // Only the next, ordinary sign-in can issue a session. Never forward the invitation handoff.
        this.joined = { userId: result.userId, shopId: result.shopId };
        const url = await this.account.start('web', null, false, { joined: this.joined });
        if (!this.destroy.destroyed) location.assign(url);
      } else if (firstShopUserId) {
        const url = await this.account.start('web', null, true, { firstShopUserId });
        if (!this.destroy.destroyed) location.assign(url);
      } else if (result.outcome === 'signed-in') {
        await this.auth.applyAuthResult(result.session);
        this.owner.authorize(ownerKey, result.session.user.id);
        await this.router.navigateByUrl(takeCoverageShare() ?? '/', { replaceUrl: true });
      } else if (result.outcome === 'app-return') {
        const link = appLink(result.returnUrl);
        this.returnUrl.set(link.href);
        document.cookie = '__Secure-retail-auto=1; Max-Age=5; Path=' + link.pathname + '; Secure; SameSite=Strict';
        if (navigator.cookieEnabled) location.assign(link);
      } else {
        this.reopenInvitation.set(!!reopenInvitation);
        await this.refused(result.outcome);
      }
    } catch (error) {
      const status = error instanceof HttpErrorResponse ? error.status : 0;
      this.outcome.set(status && status < 500 ? 'restart' : 'unavailable');
    } finally {
      this.busy.set(false);
    }
  }

  private async refused(reason: Refusal): Promise<void> {
    this.outcome.set(reason);
    if (reason === 'email-needed') await this.portal('/Account/PersonalDetails');
    if (reason === 'second-factor-needed') await this.portal('/Account/Security');
  }

  async portal(path: string): Promise<void> {
    try {
      this.details.set(new URL(path, (await this.account.bootstrap()).accountPortal).href);
    } catch {
      this.outcome.set('unavailable');
    }
  }
}
