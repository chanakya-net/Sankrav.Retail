import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, linkedSignal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { TranslocoPipe } from '@jsverse/transloco';
import { IbButtonDirective } from '@sankrav.retail/ui';

import { AuthService } from '../../../core/auth/auth.service';
import { IdentityFlowService } from '../../../core/auth/identity-flow.service';
import { AuthKitStylesComponent } from '../../../shared/styles/ui-kit/auth-kit-styles.component';

type State = 'ready' | 'confirm' | 'sending' | 'requested' | 'failed';

@Component({
  selector: 'app-account-deletion-page',
  imports: [AuthKitStylesComponent, IbButtonDirective, RouterLink, TranslocoPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './account-deletion-page.component.html',
})
export class AccountDeletionPageComponent {
  private readonly auth = inject(AuthService);
  private readonly destroyRef = inject(DestroyRef);
  readonly flow = inject(IdentityFlowService);
  readonly session = computed(() => this.auth.isAuthenticated() ? this.auth.session() : null);
  private readonly identity = computed(() => {
    const session = this.session();
    return session ? JSON.stringify([session.user.id, session.sessionId]) : null;
  });
  readonly state = linkedSignal<string | null, State>({ source: this.identity, computation: () => 'ready' });

  confirm(): void {
    const identity = this.identity();
    if (!identity || this.state() !== 'confirm') return;
    this.state.set('sending');
    this.auth.requestAccountDeletion().pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => {
        if (identity === this.identity()) this.state.set('requested');
      },
      error: () => {
        if (identity === this.identity()) this.state.set('failed');
      },
    });
  }
}
