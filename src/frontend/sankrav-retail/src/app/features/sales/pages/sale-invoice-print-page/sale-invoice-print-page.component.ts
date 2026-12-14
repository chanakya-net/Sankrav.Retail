import { closePrintView, injectScopedPrint } from '../../../../core/context/scoped-print';
import { ApiErrorMessageService, type LocalizedError } from '../../../../core/i18n/api-error-message.service';
import { CommonModule } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  inject,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute } from '@angular/router';
import { IbButtonDirective } from '@sankrav.retail/ui';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';
import { LucidePrinter, LucideX } from '@lucide/angular';
import { forkJoin, of, switchMap } from 'rxjs';

import { AuthService } from '../../../../core/auth/auth.service';
import {
  defaultShopInvoiceFormat,
  isThermalDefaultFormat,
  resolveThermalWidth,
  type NormalInvoiceTemplate,
  type ShopInvoiceFormatSettingsDto,
} from '../../../shops/services/shop-invoice-format.models';
import {
  SHOP_LOGO_FETCH_TIMEOUT_MS,
  ShopInvoiceFormatService,
} from '../../../shops/services/shop-invoice-format.service';
import { type ShopDetails, ShopService } from '../../../shops/services/shop.service';
import { SaleService } from '../../services/sale.service';
import type { SaleDto } from '../../services/sale.models';
import { SaleInvoiceA4Component } from '../../components/sale-invoice-a4.component';
import { SaleInvoiceThermalComponent } from '../../components/sale-invoice-thermal.component';
import { OfflineInvoiceAccessService, type OfflineInvoiceAccessDenial } from '../../services/offline-invoice-access.service';
import type { OfflineSaleQueueStatus } from '../../services/offline-sale-core.types';
import { mapOfflineQueuedSaleToSaleDto } from '../../services/offline-sale-invoice.mapper';
import { UiKitStylesComponent } from '../../../../shared/styles/ui-kit/ui-kit-styles.component';

type InvoiceTemplate = 'a4' | 'thermal';

const PRINT_IMAGE_LOAD_TIMEOUT_MS = 2_000;

const OFFLINE_DENIAL_KEYS: Readonly<Record<OfflineInvoiceAccessDenial, string>> = {
  NO_SESSION: 'sales.invoice.errors.activeShopNotFound',
  NO_DEVICE: 'sales.invoice.errors.offlineDeviceNotFound',
  NOT_FOUND: 'sales.invoice.errors.offlineInvoiceNotFound',
  GRACE_UNAVAILABLE: 'sales.invoice.errors.offlineAccessDenied',
  NOT_OWNER: 'sales.invoice.errors.offlineAccessDenied',
  SCOPE_CHANGED: 'sales.invoice.errors.offlineAccessDenied',
};

/** Where a queued invoice is in its journey to the server; shown beside the invoice, never printed on it. */
const DELIVERY_STATUS_KEYS: Readonly<Record<OfflineSaleQueueStatus, string>> = {
  Pending: 'sales.invoice.delivery.pending',
  Syncing: 'sales.invoice.delivery.syncing',
  Failed: 'sales.invoice.delivery.failed',
  NeedsReview: 'sales.invoice.delivery.needsReview',
  Synced: 'sales.invoice.delivery.synced',
  SyncedWithWarnings: 'sales.invoice.delivery.synced',
};

@Component({
  selector: 'app-sale-invoice-print-page',
  standalone: true,
  imports: [
    CommonModule,
    TranslocoPipe,
    IbButtonDirective,
    LucidePrinter,
    LucideX,
    SaleInvoiceA4Component,
    SaleInvoiceThermalComponent,
    UiKitStylesComponent,
  ],
  templateUrl: './sale-invoice-print-page.component.html',
  styleUrl: './sale-invoice-print-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SaleInvoicePrintPageComponent {
  private readonly print = injectScopedPrint();
  private readonly route = inject(ActivatedRoute);
  private readonly saleService = inject(SaleService);
  private readonly shopService = inject(ShopService);
  private readonly invoiceFormatService = inject(ShopInvoiceFormatService);
  private readonly authService = inject(AuthService);
  private readonly offlineInvoiceAccess = inject(OfflineInvoiceAccessService);
  private readonly transloco = inject(TranslocoService);
  private readonly elementRef = inject(ElementRef<HTMLElement>);
  private readonly injector = inject(Injector);
  private readonly destroyRef = inject(DestroyRef);
  private logoObjectUrl: string | null = null;

  readonly isLoading = signal(false);
  private readonly apiErrors = inject(ApiErrorMessageService);
  readonly localizedError = signal<LocalizedError | undefined>(undefined);
  readonly errorMessage = signal('');
  readonly sale = signal<SaleDto | null>(null);
  readonly shop = signal<ShopDetails | null>(null);
  readonly formatSettings = signal<ShopInvoiceFormatSettingsDto | null>(null);
  readonly logoUrl = signal<string | null>(null);
  readonly template = signal<InvoiceTemplate>(this.resolveInitialTemplate());
  readonly pendingSync = signal(false);
  readonly deliveryStatusKey = signal<string | null>(null);
  readonly isLegacyOfflineInvoice = computed(
    () => this.pendingSync() && !!this.sale() && !this.sale()?.document,
  );

  constructor() {
    this.destroyRef.onDestroy(() => this.revokeLogoUrl());
    this.loadInvoice();
  }

  onPrintAgain(): void {
    this.print();
  }

  switchPrintMode(mode: InvoiceTemplate): void {
    const saved = this.formatSettings();
    if (!saved || this.template() === mode) {
      return;
    }

    const normalTemplate: NormalInvoiceTemplate =
      saved.normalTemplate ?? (saved.template === 'ThermalPos' ? 'ClassicA4' : saved.template);
    const thermalWidthMm = resolveThermalWidth(saved.thermalTemplate);

    this.formatSettings.set(
      mode === 'thermal'
        ? { ...saved, template: 'ThermalPos', thermalWidthMm }
        : { ...saved, template: normalTemplate },
    );
    this.template.set(mode);
  }

  onClose(): void {
    closePrintView('/sales');
  }

  private loadInvoice(): void {
    const saleId = this.route.snapshot.paramMap.get('saleId');
    const activeShopId = this.authService.session()?.activeShopId;

    if (!saleId) {
      this.errorMessage.set('sales.invoice.errors.saleNotFound');
      return;
    }

    if (!activeShopId) {
      this.errorMessage.set('sales.invoice.errors.activeShopNotFound');
      return;
    }

    if (this.isOfflineInvoice()) {
      this.pendingSync.set(true);
      void this.loadOfflineInvoice(saleId, activeShopId);
      return;
    }

    this.pendingSync.set(false);
    this.isLoading.set(true);
    this.errorMessage.set('');
    this.localizedError.set(undefined);

    forkJoin({
      sale: this.saleService.getSaleById(saleId),
      shop: this.shopService.getShopDetails(activeShopId),
    })
      .pipe(
        switchMap(({ sale, shop }) => {
          const userId = this.authService.session()?.user.id ?? null;
          const savedFormat = shop.invoiceFormat ?? defaultShopInvoiceFormat(shop.shopId);
          this.invoiceFormatService.cacheFormat(userId, shop.shopId, savedFormat);

          const logo$ =
            savedFormat.hasLogo && savedFormat.showLogo
              ? this.invoiceFormatService.fetchLogoObjectUrl(shop.shopId, undefined, {
                  cacheVersion: savedFormat.logoUpdatedAt,
                  timeoutMs: SHOP_LOGO_FETCH_TIMEOUT_MS,
                })
              : of(null);

          return forkJoin({
            sale: of(sale),
            shop: of(shop),
            format: of(savedFormat),
            logoUrl: logo$,
          });
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: ({ sale, shop, format, logoUrl }) => {
          const { effectiveFormat, mode } = this.applyQueryTemplateOverride(format);
          this.sale.set(sale);
          this.shop.set(shop);
          this.formatSettings.set(effectiveFormat);
          this.setLogoUrl(logoUrl);
          this.template.set(mode);
          this.isLoading.set(false);
          this.printOnceRendered();
        },
        error: (error) => {
          const localized = this.apiErrors.resolve(error, {
            fallbackKey: 'sales.invoice.errors.loadFailed',
          });
          this.localizedError.set(localized);
          this.errorMessage.set(localized.messageKey);
          this.isLoading.set(false);
        },
      });
  }

  /** Nothing from the queue reaches page state until the access check has granted this very invoice. */
  private async loadOfflineInvoice(clientSaleId: string, shopId: string): Promise<void> {
    this.isLoading.set(true);
    this.errorMessage.set('');
    this.localizedError.set(undefined);

    try {
      const access = await this.offlineInvoiceAccess.read(clientSaleId);
      if (!access.granted) {
        this.errorMessage.set(OFFLINE_DENIAL_KEYS[access.reason]);
        this.isLoading.set(false);
        return;
      }

      const userId = this.authService.session()?.user.id ?? null;
      const cached = this.invoiceFormatService.readCachedFormat(userId, shopId);
      const { effectiveFormat, mode } = this.applyQueryTemplateOverride(
        cached ?? defaultShopInvoiceFormat(shopId),
      );
      this.sale.set(mapOfflineQueuedSaleToSaleDto(access.record.payload));
      this.shop.set(this.buildOfflineShopDetails(shopId));
      this.formatSettings.set(effectiveFormat);
      this.template.set(mode);
      this.deliveryStatusKey.set(DELIVERY_STATUS_KEYS[access.record.status] ?? null);
      this.isLoading.set(false);
      this.printOnceRendered();
    } catch {
      this.errorMessage.set('sales.invoice.errors.offlineLoadFailed');
      this.isLoading.set(false);
    }
  }

  /**
   * Opens the browser's print dialog once, after the invoice has rendered and its fonts have loaded, so the first copy
   * is laid out as every reprint is. Printing reads only what is on the page: it never issues, queues or renumbers.
   */
  private printOnceRendered(): void {
    afterNextRender(
      () => {
        void this.printWhenReady();
      },
      { injector: this.injector },
    );
  }

  private async printWhenReady(): Promise<void> {
    const fonts = (document as { fonts?: { ready?: Promise<unknown> } }).fonts;
    try {
      await fonts?.ready;
    } catch {
      // Proceed even if font loading reports an error.
    }

    await waitForImagesReady(this.elementRef.nativeElement, PRINT_IMAGE_LOAD_TIMEOUT_MS);
    if (!this.destroyRef.destroyed) {
      this.print();
    }
  }

  private resolveInitialTemplate(): InvoiceTemplate {
    const queryTemplate = this.route.snapshot.queryParamMap.get('template')?.toLowerCase();
    return queryTemplate === 'thermal' ? 'thermal' : 'a4';
  }

  private applyQueryTemplateOverride(
    saved: ShopInvoiceFormatSettingsDto,
  ): { readonly effectiveFormat: ShopInvoiceFormatSettingsDto; readonly mode: InvoiceTemplate } {
    const queryTemplate = this.route.snapshot.queryParamMap.get('template')?.toLowerCase();
    const normalTemplate: NormalInvoiceTemplate =
      saved.normalTemplate ?? (saved.template === 'ThermalPos' ? 'ClassicA4' : saved.template);
    const thermalWidthMm = resolveThermalWidth(saved.thermalTemplate);

    if (queryTemplate === 'thermal') {
      return {
        effectiveFormat: { ...saved, template: 'ThermalPos', thermalWidthMm },
        mode: 'thermal',
      };
    }

    if (queryTemplate === 'a4') {
      return {
        effectiveFormat: { ...saved, template: normalTemplate },
        mode: 'a4',
      };
    }

    if (isThermalDefaultFormat(saved)) {
      return {
        effectiveFormat: { ...saved, template: 'ThermalPos', thermalWidthMm },
        mode: 'thermal',
      };
    }

    return {
      effectiveFormat: { ...saved, template: normalTemplate },
      mode: 'a4',
    };
  }

  private setLogoUrl(url: string | null): void {
    this.revokeLogoUrl();
    this.logoObjectUrl = url;
    this.logoUrl.set(url);
  }

  private revokeLogoUrl(): void {
    if (this.logoObjectUrl && typeof URL.revokeObjectURL === 'function') {
      URL.revokeObjectURL(this.logoObjectUrl);
    }
    this.logoObjectUrl = null;
  }

  private isOfflineInvoice(): boolean {
    return this.route.snapshot.queryParamMap.get('offline') === '1';
  }

  /**
   * The shop shown on a legacy queued sale, which froze no document: its name only, and only from the shop the sale
   * belongs to. Tax identity is never filled in from the shop as it is now.
   */
  private buildOfflineShopDetails(shopId: string): ShopDetails {
    const activeShop =
      this.authService.session()?.shops.find((shop) => shop.shopId === shopId) ?? null;

    return {
      shopId,
      name: activeShop?.shopName ?? this.transloco.translate('shops.unknown'),
      address: '',
      city: '',
      state: '',
      pincode: '',
      contactPerson: null,
      mobileNumber: null,
      gstNumber: null,
      bankName: null,
      bankAccountNumber: null,
      bankAccountType: null,
      ifscCode: null,
      accountHolderName: null,
    };
  }
}

function waitForImagesReady(container: HTMLElement, timeoutMs: number): Promise<void> {
  const images = Array.from(container.querySelectorAll('img'));
  if (images.length === 0) {
    return Promise.resolve();
  }

  const pending = images.map((img) => {
    if (img.complete) {
      return typeof img.decode === 'function' ? img.decode().catch(() => undefined) : Promise.resolve();
    }

    return new Promise<void>((resolve) => {
      const done = () => {
        img.removeEventListener('load', done);
        img.removeEventListener('error', done);
        resolve();
      };
      img.addEventListener('load', done, { once: true });
      img.addEventListener('error', done, { once: true });
    });
  });

  return new Promise<void>((resolve) => {
    let settled = false;
    const finish = () => {
      if (settled) {
        return;
      }
      settled = true;
      clearTimeout(timer);
      resolve();
    };
    const timer = setTimeout(finish, timeoutMs);
    void Promise.all(pending).then(finish);
  });
}
