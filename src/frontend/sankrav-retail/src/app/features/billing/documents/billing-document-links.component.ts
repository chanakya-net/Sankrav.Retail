import { watchBillingChanges } from '../services/billing-realtime.service';
import { readVisibleBillingPages } from '../services/visible-billing-pages';
import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, input } from '@angular/core';
import { IbButtonDirective, IbTagComponent } from '@sankrav.retail/ui';
import { TranslocoPipe } from '@jsverse/transloco';
import { LucideDownload, LucideFileText, LucideRefreshCw } from '@lucide/angular';
import { ShopContextService } from '../../../core/context/shop-context.service';
import { BlobDownloadService } from '../../../shared/utils/blob-download.service';
import { BillingAccountAuthority } from '../services/billing-account-authority.service';
import {
  BillingAuthorityTracker,
  isAuthorizationLoss,
  isBillingAccountAccessDenied,
} from '../services/billing-authority-tracker';
import { billingDocumentFileName, type BillingDocument } from './billing-document.models';
import { BillingDocumentService } from './billing-document.service';

@Component({
  selector: 'app-billing-document-links',
  standalone: true,
  imports: [TranslocoPipe, IbButtonDirective, IbTagComponent, LucideDownload, LucideFileText, LucideRefreshCw],
  templateUrl: './billing-document-links.component.html',
  styleUrl: '../_billing-shared.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BillingDocumentLinksComponent {
  readonly account = input.required<string>();
  readonly order = input.required<string>();
  readonly autoLoad = input(false);

  private readonly context = inject(ShopContextService);
  private readonly api = inject(BillingDocumentService);
  private readonly blobs = inject(BlobDownloadService);
  private readonly authority = inject(BillingAccountAuthority);
  private readonly scope = computed(() => {
    const current = this.context.scope();
    return current ? { ...current, account: this.account(), order: this.order() } : null;
  });

  private readonly authorityTracker = new BillingAuthorityTracker(this.authority, () => this.scope());
  protected readonly rows = this.authorityTracker.resettable<readonly BillingDocument[]>(() => []);
  protected readonly currentVersionId = computed(() => this.rows()[0]?.versionId ?? null);
  protected readonly nextBeforeVersion = computed(() => {
    const list = this.rows();
    const oldest = list[list.length - 1];
    return oldest && oldest.version > 1 ? oldest.version : null;
  });
  protected readonly loaded = this.authorityTracker.resettable(() => false);
  protected readonly busy = this.authorityTracker.resettable(() => false);
  private readonly errorState = this.authorityTracker.errorSignal<string>('billing.denied');
  protected readonly error = this.errorState.value;
  private destroyed = false;

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      this.destroyed = true;
    });
    watchBillingChanges(() => this.scope()?.account, ({ account }) => {
      if (account) this.load(this.rows().length);
    }, { blocked: this.busy, loadOnMount: this.autoLoad });
  }

  protected load(minimum = 0) {
    void this.run(async (scope, current) => {
      const documents = minimum
        ? (await readVisibleBillingPages<BillingDocument, number | undefined>(undefined, minimum, async before => {
          const items = await this.api.list(scope, scope.order, before);
          const oldest = items.at(-1)?.version ?? 1;
          return { items, next: oldest > 1 ? oldest : undefined };
        }, current)).items
        : await this.api.list(scope, scope.order);
      if (!current()) {
        return;
      }
      this.confirmAuthority(scope);
      this.rows.set(documents);
      this.loaded.set(true);
    });
  }

  protected loadOlder() {
    const before = this.nextBeforeVersion();
    if (before === null) {
      return;
    }
    void this.run(async (scope, current) => {
      const older = await this.api.list(scope, scope.order, before);
      if (!current() || this.nextBeforeVersion() !== before) {
        return;
      }
      this.confirmAuthority(scope);
      if (older.length === 0) {
        return;
      }
      const existing = this.rows();
      const tail = existing[existing.length - 1];
      if (!tail || older[0].version >= tail.version) {
        this.errorState.set('billing.documents.error');
        return;
      }
      this.rows.set([...existing, ...older]);
    });
  }

  protected download(doc: BillingDocument) {
    void this.run(async (scope, current) => {
      const blob = await this.api.content(scope, scope.order, doc);
      if (!current()) {
        return;
      }
      this.confirmAuthority(scope);
      this.blobs.download(blob, billingDocumentFileName(doc.versionId));
    });
  }

  private async run(
    work: (scope: NonNullable<ReturnType<typeof this.scope>>, current: () => boolean) => Promise<void>,
  ) {
    const scope = this.scope();
    if (!scope || this.busy()) {
      return;
    }
    const epoch = this.authorityTracker.resetEpoch();
    const current = () =>
      !this.destroyed &&
      this.scope() === scope &&
      this.authorityTracker.resetEpoch() === epoch;
    this.busy.set(true);
    this.errorState.set(null);
    let ownDenial = false;
    try {
      await work(scope, current);
    } catch (failure) {
      ownDenial = await this.handleFailure(scope, current, failure);
    } finally {
      if ((current() || ownDenial) && !this.destroyed && this.scope() === scope) {
        this.busy.set(false);
      }
    }
  }

  private confirmAuthority(scope: NonNullable<ReturnType<typeof this.scope>>) {
    this.authorityTracker.confirm(scope);
  }

  private async handleFailure(
    scope: NonNullable<ReturnType<typeof this.scope>>,
    current: () => boolean,
    failure: unknown,
  ): Promise<boolean> {
    if (!current()) {
      return false;
    }
    const authLoss = isAuthorizationLoss(failure);
    const denied = await isBillingAccountAccessDenied(failure);
    if (!current()) {
      return false;
    }
    if (denied || authLoss) {
      this.rows.set([]);
      this.loaded.set(false);
      this.errorState.set('billing.denied');
      if (denied) {
        this.authorityTracker.recordDenial(scope);
        return true;
      }
      return false;
    }
    this.errorState.set('billing.documents.error');
    return false;
  }
}
