import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslocoPipe } from '@jsverse/transloco';
import { LucideArrowRightLeft, LucideInbox } from '@lucide/angular';

/** Links to the signed-in person's own billing invitations and ownership transfers. */
@Component({
  selector: 'app-subscription-inbox-links',
  standalone: true,
  imports: [RouterLink, TranslocoPipe, LucideArrowRightLeft, LucideInbox],
  template: `
    <div class="billing-actions">
      <a class="billing-nav-link" routerLink="/billing/invitations" data-testid="billing-inbox-link">
        <svg lucideInbox [size]="14" aria-hidden="true" />
        {{ 'billing.invitations.heading' | transloco }}
      </a>
      <a
        class="billing-nav-link"
        routerLink="/billing/ownership-transfers"
        data-testid="billing-transfer-inbox-link"
      >
        <svg lucideArrowRightLeft [size]="14" aria-hidden="true" />
        {{ 'billing.transfer.inbox' | transloco }}
      </a>
    </div>
  `,
  styleUrl: '../_billing-shared.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SubscriptionInboxLinksComponent {}
