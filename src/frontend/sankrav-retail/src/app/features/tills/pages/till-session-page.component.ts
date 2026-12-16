import { CurrencyPipe, DatePipe, KeyValuePipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  inject,
  signal,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import {
  IbButtonDirective,
  IbEmptyStateComponent,
  IbErrorBannerComponent,
  IbKbdComponent,
  IbShortcutRegistryService,
  IbTagComponent,
} from '@sankrav.retail/ui';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';
import {
  LucideArrowDownLeft,
  LucideArrowUpRight,
  LucideCheck,
  LucideCircleCheck,
  LucideClock,
  LucideHistory,
  LucideLock,
  LucidePrinter,
  LucideRefreshCw,
  LucideUnlock,
  LucideWallet,
} from '@lucide/angular';
import { firstValueFrom } from 'rxjs';

import { AuthService } from '../../../core/auth/auth.service';
import { sameOwner } from '../../../core/context/shop-scope';
import { PageSkeletonComponent } from '../../../shared/components/page-skeleton/page-skeleton.component';
import { DefinitionAccessNoticeComponent } from '../../billing/status/definition-access-notice.component';
import { OperatingAccessHintService } from '../../billing/status/operating-access-hint.service';
import { TillSessionHistoryComponent } from '../components/till-session-history.component';
import { TillSessionLedgerComponent } from '../components/till-session-ledger.component';
import { TillSessionLedger } from '../services/till-session-ledger';
import { TillPendingActionsComponent } from '../components/till-pending-actions.component';
import { TillContextService } from '../services/till-context.service';
import { TillDraftService } from '../services/till-draft.service';
import { tillActionErrorKey } from '../services/till-errors';
import { tillEvidenceLabel } from '../services/till-labels';
import type { TillSession } from '../services/till.models';
import { TillService } from '../services/till.service';

@Component({
  selector: 'app-till-session-page',
  standalone: true,
  imports: [
    CurrencyPipe,
    DatePipe,
    DefinitionAccessNoticeComponent,
    FormsModule,
    IbButtonDirective,
    IbEmptyStateComponent,
    IbErrorBannerComponent,
    IbKbdComponent,
    IbTagComponent,
    KeyValuePipe,
    LucideArrowDownLeft,
    LucideArrowUpRight,
    LucideCheck,
    LucideCircleCheck,
    LucideClock,
    LucideHistory,
    LucideLock,
    LucidePrinter,
    LucideRefreshCw,
    LucideUnlock,
    PageSkeletonComponent,
    RouterLink,
    TillPendingActionsComponent,
    TillSessionLedgerComponent,
    TillSessionHistoryComponent,
    TranslocoPipe,
  ],
  providers: [TillSessionLedger],
  templateUrl: './till-session-page.component.html',
  styleUrl: './till-session-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TillSessionPageComponent {
  readonly ledger = inject(TillSessionLedger);
  readonly showDetails = signal(false);
  readonly emptyIcon = LucideWallet.icon;
  readonly evidenceLabel = tillEvidenceLabel;
  readonly context = inject(TillContextService);
  readonly access = inject(OperatingAccessHintService);

  private readonly api = inject(TillService);
  private readonly auth = inject(AuthService);
  private readonly drafts = inject(TillDraftService);
  private readonly shortcuts = inject(IbShortcutRegistryService);
  private readonly transloco = inject(TranslocoService);
  private readonly destroyRef = inject(DestroyRef);

  readonly isOwner = computed(
    () =>
      (
        this.auth.session()?.shops.find((x) => x.shopId === this.auth.session()?.activeShopId)
          ?.role ?? ''
      ).toLowerCase() === 'owner',
  );

  readonly history = signal<TillSession[]>([]);
  readonly detail = this.ledger.detail;
  readonly error = signal('');
  readonly busy = signal(false);
  readonly initialLoading = signal(true);
  readonly pending = signal(0);
  readonly page = signal(1);
  readonly total = signal<number | null>(null);
  readonly setupPanel = signal<'open' | null>(null);

  readonly openSessionCount = computed(
    () => this.history().filter((session) => session.state === 'Open').length,
  );
  readonly ownOpenSession = computed(() => {
    const userId = this.context.owner()?.userId;
    if (!userId) {
      return null;
    }
    return (
      this.context.sessions().find((session) => session.state === 'Open' && session.cashierId === userId) ??
      this.history().find((session) => session.state === 'Open' && session.cashierId === userId) ??
      null
    );
  });

  readonly selectedSession = computed(() => this.detail()?.session ?? null);
  readonly selectedOverdue = computed(() => {
    const s = this.selectedSession();
    return !!s && this.overdue(s);
  });
  readonly selectedIsOwn = computed(() => {
    const s = this.selectedSession();
    return !!s && this.isOwnSession(s);
  });
  readonly selectedCanClose = computed(() => this.selectedIsOwn() || this.isOwner());
  readonly countedCash = signal<number | null>(null);
  readonly selectedVariance = computed(() => {
    const s = this.selectedSession();
    const counted = this.countedCash();
    return s && counted !== null ? counted - s.expectedCash : null;
  });
  readonly selectedOverdueVarianceBlocked = computed(
    () =>
      this.selectedOverdue() &&
      !this.isOwner() &&
      this.selectedVariance() !== null &&
      this.selectedVariance() !== 0,
  );
  readonly selectedCloseReasonRequired = computed(
    () => this.selectedOverdue() || (this.selectedVariance() !== null && this.selectedVariance() !== 0),
  );

  name = '';
  openingFloat: number | null = null;
  amount = 0;
  transferReason = '';
  closeReason = '';
  reason = '';
  overrideReason = '';
  finalizeOverdue = false;

  constructor() {
    void this.reload();
    this.shortcuts.registerMany(
      [
        {
          id: 'tills-refresh',
          keys: 'r',
          displayKeys: ['R'],
          label: this.transloco.translate('tills.refresh'),
          group: this.transloco.translate('shell.shortcutGroups.screen'),
          enabled: () => !this.busy(),
          run: () => void this.reload(),
        },
      ],
      this.destroyRef,
    );
  }

  async reload(): Promise<void> {
    const owner = this.context.owner();
    if (!owner) {
      this.initialLoading.set(false);
      return;
    }
    this.busy.set(true);
    this.error.set('');
    try {
      await this.context.refresh();
      const [sessions, actions] = await Promise.all([
        firstValueFrom(this.api.sessions(this.page())),
        this.drafts.list(owner),
      ]);
      if (!sameOwner(owner, this.context.owner())) {
        return;
      }
      this.history.set(sessions.items);
      this.total.set(sessions.totalCount);
      if (sessions.totalCount === 0) {
        this.page.set(1);
      }
      this.pending.set(actions.filter((x) => x.pending).length);
      if (!sessions.items.some((session) => session.id === this.ledger.selectedId())) {
        await this.inspect(sessions.items[0]?.id ?? '');
      } else {
        await this.ledger.refresh();
      }
    } catch {
      if (sameOwner(owner, this.context.owner())) {
        this.error.set('tills.loadError');
      }
    } finally {
      this.busy.set(false);
      this.initialLoading.set(false);
    }
  }

  async inspect(id: string): Promise<void> {
    if (this.ledger.selectedId() !== id) {
      this.countedCash.set(null);
      this.amount = 0;
      this.transferReason = '';
      this.closeReason = '';
      this.overrideReason = '';
      this.reason = '';
      this.finalizeOverdue = false;
      this.showDetails.set(false);
    }
    await this.ledger.select(id);
  }

  async act(
    action: string,
    target: string,
    cycle: string,
    payload: Record<string, unknown>,
    path: string,
  ): Promise<void> {
    const owner = this.context.owner();
    if (!owner || this.busy()) {
      return;
    }
    if (['open', 'cash-movement'].includes(action) && this.access.blockingMessage()) {
      return;
    }
    const scope = this.access.scope();
    if (!navigator.onLine) {
      this.error.set('tills.onlineLifecycleRequired');
      return;
    }
    if (!this.context.enabled()) {
      this.error.set('tills.disabled');
      return;
    }
    this.busy.set(true);
    this.error.set('');
    try {
      await firstValueFrom(this.api.execute(owner, action, target, cycle, payload, path));
      if (!sameOwner(owner, this.context.owner())) {
        return;
      }
      if (action === 'open') {
        this.name = '';
        this.openingFloat = null;
        this.setupPanel.set(null);
      }
      if (action === 'cash-movement') {
        this.amount = 0;
        this.transferReason = '';
      }
      if (action === 'close') {
        this.countedCash.set(null);
        this.closeReason = '';
        this.overrideReason = '';
        this.finalizeOverdue = false;
      }
      await this.reload();
    } catch (error) {
      if (sameOwner(owner, this.context.owner())) {
        this.access.reportRefusal(error, scope);
        this.error.set(tillActionErrorKey(error));
      }
    } finally {
      this.busy.set(false);
    }
  }

  open(): void {
    const owner = this.context.owner();
    if (!owner) {
      return;
    }
    const validationError = this.validateOpen();
    if (validationError) {
      this.error.set(validationError);
      return;
    }
    const previous = this.history().find((x) => x.cashierId === owner.userId);
    void this.act(
      'open',
      owner.userId,
      previous?.id ?? crypto.randomUUID(),
      {
        name: this.name.trim(),
        openingFloat: this.openingFloat,
      },
      '/tills/sessions',
    );
  }

  move(direction: 1 | -1): void {
    const s = this.detail()?.session;
    if (!s || this.overdue(s) || !this.isOwnSession(s)) {
      return;
    }
    if (!Number.isFinite(this.amount) || this.amount <= 0 || !this.transferReason.trim()) {
      this.error.set('tills.errors.transferRequired');
      return;
    }
    void this.act(
      'cash-movement',
      s.id,
      String(s.version),
      {
        direction,
        amount: this.amount,
        reason: this.transferReason.trim(),
        expectedVersion: s.version,
      },
      `/tills/sessions/${s.id}/cash-movements`,
    );
  }

  close(): void {
    const s = this.detail()?.session;
    if (!s || !this.canClose(s)) {
      return;
    }
    const validationError = this.validateClose(s);
    if (validationError) {
      this.error.set(validationError);
      return;
    }
    const overrideReason = !this.isOwnSession(s) ? this.overrideReason.trim() : null;
    void this.act(
      'close',
      s.id,
      'close',
      {
        countedCash: this.countedCash(),
        reason: this.closeReason.trim() || null,
        expectedVersion: s.version,
        overrideReason,
        finalizeOverdue: this.finalizeOverdue,
      },
      `/tills/sessions/${s.id}/close`,
    );
  }

  review(): void {
    const s = this.detail()?.session;
    if (!s || !this.isOwner()) {
      return;
    }
    if (!this.reason.trim()) {
      this.error.set('tills.errors.reviewReasonRequired');
      return;
    }
    void this.act(
      'review',
      s.id,
      'review',
      { reason: this.reason.trim(), expectedVersion: s.version },
      `/tills/sessions/${s.id}/review`,
    );
  }

  overdue(s: TillSession): boolean {
    const capability = this.context.capability();
    return !!capability && s.state === 'Open' && s.businessDate !== capability.businessDate;
  }

  isOwnSession(s: TillSession): boolean {
    return s.cashierId === this.context.owner()?.userId;
  }

  canClose(s: TillSession): boolean {
    return this.isOwnSession(s) || this.isOwner();
  }

  onHistoryPageChange(nextPage: number): void {
    this.page.set(nextPage);
    void this.reload();
  }

  toggleSetupPanel(panel: 'open'): void {
    this.error.set('');
    this.setupPanel.update((current) => (current === panel ? null : panel));
  }

  private validateOpen(): string | null {
    if (this.ownOpenSession()) {
      return 'tills.errors.cashierAlreadyOpen';
    }
    if (!this.name.trim()) {
      return 'tills.errors.nameRequired';
    }
    if (
      this.openingFloat === null ||
      !Number.isFinite(this.openingFloat) ||
      this.openingFloat < 0
    ) {
      return 'tills.errors.openingFloatRequired';
    }
    return null;
  }

  private validateClose(s: TillSession): string | null {
    const counted = this.countedCash();
    if (!this.isOwnSession(s) && !this.overrideReason.trim()) {
      return 'tills.overrideRequired';
    }
    if (counted === null || !Number.isFinite(counted) || counted < 0) {
      return 'tills.varianceReason';
    }
    if (this.overdue(s)) {
      if (!this.isOwner() && counted !== s.expectedCash) {
        return 'tills.errors.overdueVarianceRequiresOwner';
      }
      if (!this.finalizeOverdue || !this.closeReason.trim()) {
        return 'tills.overdueWarning';
      }
      return null;
    }
    if (counted !== s.expectedCash && !this.closeReason.trim()) {
      return 'tills.varianceReason';
    }
    return null;
  }
}
