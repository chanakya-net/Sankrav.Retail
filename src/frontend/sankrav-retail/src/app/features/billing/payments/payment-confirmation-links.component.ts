import { watchBillingChanges } from '../services/billing-realtime.service';
import { readVisibleBillingPages } from '../services/visible-billing-pages';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  Injector,
  afterNextRender,
  computed,
  inject,
  input,
  signal,
} from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { IbButtonDirective } from '@sankrav.retail/ui';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';
import { LucideDownload, LucideFileText, LucideReceipt } from '@lucide/angular';
import { ShopContextService } from '../../../core/context/shop-context.service';
import { BlobDownloadService } from '../../../shared/utils/blob-download.service';
import { BillingAccountAuthority } from '../services/billing-account-authority.service';
import {
  BillingAuthorityTracker,
  isAuthorizationLoss,
  isBillingAccountAccessDenied,
} from '../services/billing-authority-tracker';
import { CONFIRMATION_PAGE_SIZE, type PaymentConfirmation } from './payment-confirmation.models';
import { formatBillingInstant } from '../status/subscription-status.models';
import { PaymentConfirmationService } from './payment-confirmation.service';

type Announcement =
  | { readonly kind: 'none' | 'loading' }
  | { readonly kind: 'shown'; readonly count: number }
  | { readonly kind: 'started'; readonly reference: string };

const KEY = 'billing.checkout.payment.confirmation.';

/**
 * Verified payment confirmations of one accepted order. One status line says what the last action did (loaded,
 * empty, download started); failures are a separate alert. Answers from a retired account/order scope are dropped,
 * and focus returns to the control that started the action (or the first new receipt after More).
 */
@Component({
  selector: 'app-payment-confirmation-links',
  standalone: true,
  imports: [RouterLink, TranslocoPipe, IbButtonDirective, LucideDownload, LucideFileText, LucideReceipt],
  templateUrl: './payment-confirmation-links.component.html',
  styleUrl: '../_billing-shared.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PaymentConfirmationLinksComponent {
  readonly account = input.required<string>();
  readonly order = input.required<string>();
  readonly autoLoad = input(false);
  private readonly context = inject(ShopContextService);
  private readonly api = inject(PaymentConfirmationService);
  private readonly blobs = inject(BlobDownloadService);
  private readonly authority = inject(BillingAccountAuthority);
  private readonly transloco = inject(TranslocoService);
  private readonly injector = inject(Injector);
  private readonly scope = computed(() => {
    const scope = this.context.scope();
    return scope ? { ...scope, account: this.account(), order: this.order() } : null;
  });
  protected readonly rows = signal<readonly PaymentConfirmation[]>([]);
  protected readonly busy = signal(false);
  protected readonly hasMore = signal(false);
  protected readonly error = signal<'listError' | 'error' | 'denied' | null>(null);
  private readonly status = signal<Announcement>({ kind: 'none' });
  private readonly language = toSignal(this.transloco.langChanges$, { initialValue: this.transloco.getActiveLang() });
  protected readonly announcement = computed(() => {
    this.language();
    const status = this.status();
    switch (status.kind) {
      case 'loading':
        return this.transloco.translate(`${KEY}loading`);
      case 'shown':
        return status.count === 0
          ? this.transloco.translate(`${KEY}empty`)
          : this.transloco.translate(`${KEY}${status.count === 1 ? 'shownOne' : 'shown'}`, { count: status.count });
      case 'started':
        return this.transloco.translate(`${KEY}downloadStarted`, { reference: status.reference });
      default:
        return '';
    }
  });
  private destroyed = false;
  private generation = 0;
  private readonly authorityTracker: BillingAuthorityTracker;

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      this.destroyed = true;
      this.generation++;
    });
    this.authorityTracker = new BillingAuthorityTracker(
      this.authority,
      () => this.scope(),
      (denied) => this.clearState(denied ? 'denied' : null),
      () => this.error.set(null),
    );
    watchBillingChanges(() => this.scope()?.account, ({ account }) => {
      if (account) this.load(false, undefined, this.rows().length);
    }, { blocked: this.busy, loadOnMount: this.autoLoad });
  }

  protected load(more = false, trigger?: HTMLElement, minimum = 0) {
    void this.run('listError', trigger, async (scope, current) => {
      const prior = more ? this.rows() : [];
      this.status.set({ kind: 'loading' });
      const cursor = prior.at(-1)?.confirmationId;
      const rows = minimum > CONFIRMATION_PAGE_SIZE
        ? (await readVisibleBillingPages(cursor, minimum, async after => {
          const items = await this.api.list(scope, scope.order, after);
          return { items, next: items.length === CONFIRMATION_PAGE_SIZE ? items.at(-1)?.confirmationId : undefined };
        }, current)).items
        : await this.api.list(scope, scope.order, cursor);
      if (!current()) {
        return;
      }
      this.confirmAuthority(scope);
      const combined = [...prior, ...rows];
      if (new Set(combined.map((row) => row.confirmationId)).size !== combined.length) {
        throw new Error('Repeated confirmation page');
      }
      this.rows.set(combined);
      this.hasMore.set(rows.length > 0 && rows.length % CONFIRMATION_PAGE_SIZE === 0);
      this.status.set({ kind: 'shown', count: combined.length });
      return more && rows.length ? prior.length : undefined;
    });
  }

  protected amount(paise: number, currency: string): string {
    return new Intl.NumberFormat(this.language(), { style: 'currency', currency }).format(paise / 100);
  }

  protected verifiedAt(row: PaymentConfirmation): string | null {
    return formatBillingInstant(row.verifiedAt, this.language(), true);
  }

  protected download(row: PaymentConfirmation, trigger?: HTMLElement) {
    void this.run('error', trigger, async (scope, current) => {
      const blob = await this.api.document(scope, scope.order, row.confirmationId);
      if (!current()) {
        return;
      }
      this.confirmAuthority(scope);
      this.blobs.download(blob, `payment-confirmation-${row.reference}.txt`);
      this.status.set({ kind: 'started', reference: row.reference });
      return undefined;
    });
  }

  private async run(
    failure: 'listError' | 'error',
    trigger: HTMLElement | undefined,
    work: (scope: NonNullable<ReturnType<typeof this.scope>>, current: () => boolean) => Promise<number | undefined>,
  ) {
    const scope = this.scope();
    if (!scope || this.busy()) {
      return;
    }
    const generation = this.generation;
    const revision = this.authority.state(scope.userId, scope.account).revision;
    const current = () =>
      !this.destroyed &&
      this.scope() === scope &&
      this.generation === generation &&
      this.authority.state(scope.userId, scope.account).revision === revision;
    this.busy.set(true);
    this.error.set(null);
    this.authorityTracker.clearDenialAlert();
    let next: number | undefined;
    let ownDenial = false;
    try {
      next = await work(scope, current);
    } catch (caught) {
      ownDenial = await this.handleFailure(scope, current, failure, caught);
    } finally {
      if ((current() || ownDenial) && !this.destroyed && this.scope() === scope) {
        this.busy.set(false);
        this.restoreFocus(trigger, next);
      }
    }
  }

  private confirmAuthority(scope: NonNullable<ReturnType<typeof this.scope>>) {
    this.authorityTracker.confirm(scope);
  }

  private async handleFailure(
    scope: NonNullable<ReturnType<typeof this.scope>>,
    current: () => boolean,
    failure: 'listError' | 'error',
    caught: unknown,
  ): Promise<boolean> {
    if (!current()) {
      return false;
    }
    const authLoss = isAuthorizationLoss(caught);
    const denied = await isBillingAccountAccessDenied(caught);
    if (!current()) {
      return false;
    }
    this.status.set({ kind: 'none' });
    if (!authLoss) {
      this.error.set(failure);
      return false;
    }
    this.rows.set([]);
    this.hasMore.set(false);
    this.error.set('denied');
    if (denied) {
      this.authorityTracker.recordDenial(scope);
      return true;
    }
    return false;
  }

  private clearState(error: 'listError' | 'error' | 'denied' | null) {
    this.generation++;
    this.rows.set([]);
    this.hasMore.set(false);
    this.busy.set(false);
    this.error.set(error);
    this.status.set({ kind: 'none' });
  }

  /** A disabled or removed trigger drops focus; return to the next receipt, trigger, last receipt, or list control. */
  private restoreFocus(trigger: HTMLElement | undefined, row: number | undefined) {
    const section = trigger?.closest('section');
    afterNextRender(
      () => {
        const active = document.activeElement;
        const lost = this.canRestoreFocus(active, trigger);
        if (!lost) {
          return;
        }
        const downloads = section?.querySelectorAll<HTMLElement>('[data-testid="confirmation-download"]');
        const fallback =
          downloads && downloads.length > 0
            ? downloads[downloads.length - 1]
            : (section?.querySelector<HTMLElement>('[data-testid="confirmation-list"]') ?? undefined);
        const target = row !== undefined ? downloads?.[row] : trigger?.isConnected ? trigger : fallback;
        if (target?.isConnected) {
          (target.querySelector<HTMLElement>('button') ?? target).focus();
        }
      },
      { injector: this.injector },
    );
  }

  private canRestoreFocus(active: Element | null, trigger: HTMLElement | undefined) {
    return active === document.body || active === null || active === trigger || !!trigger?.contains(active);
  }
}
