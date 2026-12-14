import { ChangeDetectionStrategy, Component, DestroyRef, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { IbButtonDirective, IbDialogComponent, IbErrorBannerComponent } from '@sankrav.retail/ui';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';
import { LucideCheck, LucideImage, LucideMaximize2, LucideTrash2, LucideUpload } from '@lucide/angular';
import { finalize, type Subscription } from 'rxjs';

import { ShopContextService } from '../../../../core/context/shop-context.service';
import type { ShopScope } from '../../../../core/context/shop-scope';
import { SaleInvoiceA4Component } from '../../../sales/components/sale-invoice-a4.component';
import { SaleInvoiceThermalComponent } from '../../../sales/components/sale-invoice-thermal.component';
import {
  INVOICE_ACCENT_OPTIONS,
  NORMAL_TEMPLATE_OPTIONS,
  THERMAL_TEMPLATE_OPTIONS,
  defaultShopInvoiceFormat,
  resolveThermalWidth,
  serializeEditableInvoiceFormat,
  toUpdateInvoiceFormatRequest,
  type InvoiceDefaultPrintMode,
  type InvoiceLogoAlignment,
  type InvoiceLogoSize,
  type NormalInvoiceTemplate,
  type ShopInvoiceFormatSettingsDto,
  type ThermalInvoiceTemplate,
} from '../../services/shop-invoice-format.models';
import { ShopInvoiceFormatService } from '../../services/shop-invoice-format.service';
import { ShopLogoResizerService } from '../../services/shop-logo-resizer.service';
import { shopLicenceRefusal, type ShopLicenceRefusal } from '../../services/shop-setup-access';
import type { ShopDetails } from '../../services/shop.service';
import { buildPreviewInvoiceDocument, type PreviewShopIdentity } from './shop-invoice-format-preview.util';

@Component({
  selector: 'app-shop-invoice-format-editor',
  standalone: true,
  imports: [
    FormsModule,
    IbButtonDirective,
    IbDialogComponent,
    IbErrorBannerComponent,
    LucideCheck,
    LucideImage,
    LucideMaximize2,
    LucideTrash2,
    LucideUpload,
    SaleInvoiceA4Component,
    SaleInvoiceThermalComponent,
    TranslocoPipe,
  ],
  templateUrl: './shop-invoice-format-editor.component.html',
  styleUrl: './shop-invoice-format-editor.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ShopInvoiceFormatEditorComponent {
  private readonly service = inject(ShopInvoiceFormatService);
  private readonly logoResizer = inject(ShopLogoResizerService);
  private readonly context = inject(ShopContextService);
  private readonly transloco = inject(TranslocoService);
  private readonly destroyRef = inject(DestroyRef);

  private activeRead?: Subscription;
  private activeLogoRead?: Subscription;
  private logoObjectUrl: string | null = null;
  private loadedShopId: string | null = null;
  private destroyed = false;

  readonly shopId = input<string>('');
  readonly shopDetails = input<ShopDetails | PreviewShopIdentity | null>(null);
  readonly canEdit = input<boolean>(true);
  readonly disabled = input<boolean>(false);
  readonly draftMode = input<boolean>(false);
  readonly initialDraft = input<ShopInvoiceFormatSettingsDto | null>(null);
  readonly initialLogoFile = input<File | null>(null);
  readonly licenceRefused = output<ShopLicenceRefusal>();
  readonly formatSaved = output<ShopInvoiceFormatSettingsDto>();
  readonly draftChange = output<ShopInvoiceFormatSettingsDto>();
  readonly logoFileChange = output<File | null>();
  readonly logoBusyChange = output<boolean>();

  readonly normalOptions = NORMAL_TEMPLATE_OPTIONS;
  readonly thermalOptions = THERMAL_TEMPLATE_OPTIONS;
  readonly accentOptions = INVOICE_ACCENT_OPTIONS;
  readonly logoSizes: readonly InvoiceLogoSize[] = ['Small', 'Medium', 'Large'];
  readonly logoAlignments: readonly InvoiceLogoAlignment[] = ['Left', 'Center', 'Right'];

  readonly loading = signal(false);
  readonly saving = signal(false);
  readonly uploadingLogo = signal(false);
  readonly saved = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly logoErrorKey = signal<string | null>(null);
  readonly logoUrl = signal<string | null>(null);
  readonly previewKind = signal<InvoiceDefaultPrintMode>('Normal');
  readonly expandedPreview = signal(false);

  readonly savedSettings = signal<ShopInvoiceFormatSettingsDto | null>(null);
  readonly draft = signal<ShopInvoiceFormatSettingsDto>(defaultShopInvoiceFormat(''));

  readonly isReadOnly = computed(() => !this.canEdit() || this.disabled());
  readonly normalPreviewSettings = computed<ShopInvoiceFormatSettingsDto>(() => {
    const current = this.draft();
    return { ...current, template: current.normalTemplate };
  });
  readonly thermalPreviewSettings = computed<ShopInvoiceFormatSettingsDto>(() => {
    const current = this.draft();
    return {
      ...current,
      template: 'ThermalPos',
      thermalWidthMm: resolveThermalWidth(current.thermalTemplate),
    };
  });
  readonly activeNormalMeta = computed(
    () => this.normalOptions.find((t) => t.id === this.draft().normalTemplate) ?? this.normalOptions[0],
  );
  readonly activeThermalMeta = computed(
    () => this.thermalOptions.find((t) => t.id === this.draft().thermalTemplate) ?? this.thermalOptions[0],
  );
  readonly isDirty = computed(() => {
    const saved = this.savedSettings();
    if (!saved) {
      return false;
    }
    return serializeEditableInvoiceFormat(saved) !== serializeEditableInvoiceFormat(this.draft());
  });

  readonly previewDocument = computed(() =>
    buildPreviewInvoiceDocument(
      this.shopDetails(),
      this.transloco.translate('shops.invoiceFormat.preview.defaultShopName'),
      this.transloco.translate('shops.invoiceFormat.preview.sampleBuyer'),
      [
        this.transloco.translate('shops.invoiceFormat.preview.sampleItemOne'),
        this.transloco.translate('shops.invoiceFormat.preview.sampleItemTwo'),
      ],
    ),
  );

  constructor() {
    this.destroyRef.onDestroy(() => {
      this.destroyed = true;
      if (this.uploadingLogo()) this.logoBusyChange.emit(false);
      this.cancelReads();
      this.revokeLogoUrl();
    });
    if (typeof this.context.onDetach === 'function') {
      this.destroyRef.onDestroy(
        this.context.onDetach(() => {
          this.cancelReads();
          this.revokeLogoUrl();
          this.loadedShopId = null;
          this.savedSettings.set(null);
        }),
      );
    }

    effect(() => {
      if (this.draftMode()) {
        const seed = this.initialDraft();
        const initialFile = this.initialLogoFile();
        if (seed && this.loadedShopId !== '__draft__') {
          this.loadedShopId = '__draft__';
          untracked(() => {
            this.draft.set(seed);
            this.previewKind.set(seed.defaultPrintMode);
            if (initialFile && typeof URL.createObjectURL === 'function') {
              this.setLogoUrl(URL.createObjectURL(initialFile));
            }
          });
        }
        return;
      }
      const targetShopId = this.shopId();
      const scope = this.context.scope();
      if (!targetShopId || !scope?.shopId || targetShopId === this.loadedShopId) {
        return;
      }
      untracked(() => this.load(scope, targetShopId));
    });
  }

  selectNormalTemplate(normalTemplate: NormalInvoiceTemplate): void {
    if (this.isReadOnly()) return;
    const mode = this.draft().defaultPrintMode;
    this.patchDraft({ normalTemplate, template: mode === 'Normal' ? normalTemplate : 'ThermalPos' });
    this.previewKind.set('Normal');
  }

  selectThermalTemplate(thermalTemplate: ThermalInvoiceTemplate): void {
    if (this.isReadOnly()) return;
    this.patchDraft({ thermalTemplate, thermalWidthMm: resolveThermalWidth(thermalTemplate) });
    this.previewKind.set('Thermal');
  }

  selectDefaultPrintMode(defaultPrintMode: InvoiceDefaultPrintMode): void {
    if (this.isReadOnly()) return;
    const normal = this.draft().normalTemplate;
    this.patchDraft({ defaultPrintMode, template: defaultPrintMode === 'Thermal' ? 'ThermalPos' : normal });
    this.previewKind.set(defaultPrintMode);
  }

  selectAccent(accentColor: string): void {
    if (!this.isReadOnly()) this.patchDraft({ accentColor });
  }

  selectLogoSize(logoSize: InvoiceLogoSize): void {
    if (!this.isReadOnly()) this.patchDraft({ logoSize });
  }

  selectLogoAlignment(logoAlignment: InvoiceLogoAlignment): void {
    if (!this.isReadOnly()) this.patchDraft({ logoAlignment });
  }

  onCheckboxChange(
    field:
      | 'showLogo'
      | 'thermalMonochromeLogo'
      | 'showHsnSummary'
      | 'showBuyerDetails'
      | 'showPaymentDetails'
      | 'showSignatory',
    event: Event,
  ): void {
    const inputEl = event.target as HTMLInputElement | null;
    if (inputEl && !this.isReadOnly()) this.patchDraft({ [field]: inputEl.checked });
  }

  updateTextField(field: 'shopTagline' | 'upiId' | 'footerNote', value: string): void {
    if (!this.isReadOnly()) this.patchDraft({ [field]: value || null });
  }

  async onLogoFileSelected(event: Event): Promise<void> {
    if (this.isReadOnly() || this.uploadingLogo()) return;
    const inputEl = event.target as HTMLInputElement;
    const file = inputEl.files?.[0];
    inputEl.value = '';
    if (!file) return;

    const initialDraftMode = this.draftMode();
    const initialShopId = this.shopId();
    const initialScope = this.context.scope();
    if (!initialDraftMode && (!initialScope?.shopId || !initialShopId)) return;

    this.logoErrorKey.set(null);
    this.errorKey.set(null);
    this.setUploadingLogo(true);
    const prepared = await this.logoResizer.prepareForUpload(file);
    if (this.selectionContextChanged(initialDraftMode, initialShopId, initialScope)) {
      if (!this.destroyed) this.setUploadingLogo(false);
      return;
    }
    if (!prepared.ok) {
      this.setUploadingLogo(false);
      this.logoErrorKey.set(prepared.errorKey);
      return;
    }

    this.applyPreparedLogo(initialDraftMode, initialShopId, initialScope, prepared.file);
  }

  private applyPreparedLogo(
    draftMode: boolean,
    shopId: string,
    scope: ShopScope | null,
    resizedFile: File,
  ): void {
    const localPreviewUrl = typeof URL.createObjectURL === 'function' ? URL.createObjectURL(resizedFile) : null;
    if (draftMode) {
      this.setUploadingLogo(false);
      this.setLogoUrl(localPreviewUrl);
      this.patchDraft({ hasLogo: true, showLogo: true });
      this.logoFileChange.emit(resizedFile);
      return;
    }
    if (scope) {
      this.uploadResizedLogo(scope, shopId, resizedFile, localPreviewUrl);
      return;
    }
    if (localPreviewUrl && typeof URL.revokeObjectURL === 'function') URL.revokeObjectURL(localPreviewUrl);
    this.setUploadingLogo(false);
  }

  private selectionContextChanged(
    initialDraftMode: boolean,
    initialShopId: string,
    initialScope: ShopScope | null,
  ): boolean {
    return (
      this.destroyed ||
      this.draftMode() !== initialDraftMode ||
      this.shopId() !== initialShopId ||
      this.context.scope() !== initialScope
    );
  }

  private uploadResizedLogo(
    scope: ShopScope,
    targetShopId: string,
    resizedFile: File,
    localPreviewUrl: string | null,
  ): void {
    this.service
      .uploadLogo(scope, targetShopId, resizedFile, this.savedSettings()?.version)
      .pipe(takeUntilDestroyed(this.destroyRef), finalize(() => this.setUploadingLogo(false)))
      .subscribe({
        next: (updated) => {
          this.applyServerLogoMetadata(updated);
          if (localPreviewUrl) this.setLogoUrl(localPreviewUrl);
          else this.loadLogoBlob(scope, targetShopId);
          this.saved.set(true);
          this.formatSaved.emit(updated);
        },
        error: (err: { status?: number; error?: unknown }) => {
          if (localPreviewUrl && typeof URL.revokeObjectURL === 'function') URL.revokeObjectURL(localPreviewUrl);
          this.handleMutationError(err, true);
        },
      });
  }

  private setUploadingLogo(busy: boolean): void {
    this.uploadingLogo.set(busy);
    this.logoBusyChange.emit(busy);
  }

  onRemoveLogo(): void {
    if (this.isReadOnly() || this.uploadingLogo() || !this.draft().hasLogo) {
      return;
    }
    if (this.draftMode()) {
      this.logoErrorKey.set(null);
      this.setLogoUrl(null);
      this.patchDraft({ hasLogo: false });
      this.logoFileChange.emit(null);
      return;
    }
    const scope = this.context.scope();
    const targetShopId = this.shopId();
    if (!scope?.shopId || !targetShopId) {
      return;
    }

    this.logoErrorKey.set(null);
    this.setUploadingLogo(true);
    this.service
      .removeLogo(scope, targetShopId, this.savedSettings()?.version)
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.setUploadingLogo(false)),
      )
      .subscribe({
        next: (updated) => {
          this.applyServerLogoMetadata(updated);
          this.setLogoUrl(null);
          this.saved.set(true);
          this.formatSaved.emit(updated);
        },
        error: (err: { status?: number; error?: unknown }) => this.handleMutationError(err, true),
      });
  }

  save(): void {
    if (this.isReadOnly() || this.saving()) {
      return;
    }
    const scope = this.context.scope();
    const targetShopId = this.shopId();
    if (!scope?.shopId || !targetShopId) {
      return;
    }

    const current = this.draft();
    this.saving.set(true);
    this.errorKey.set(null);
    this.saved.set(false);

    this.service
      .update(
        scope,
        targetShopId,
        toUpdateInvoiceFormatRequest(current, this.savedSettings()?.version ?? current.version),
      )
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.saving.set(false)),
      )
      .subscribe({
        next: (updated) => {
          this.savedSettings.set(updated);
          this.draft.set(updated);
          this.saved.set(true);
          this.formatSaved.emit(updated);
        },
        error: (err: { status?: number; error?: unknown }) => this.handleMutationError(err, false),
      });
  }

  private load(scope: ShopScope, targetShopId: string): void {
    this.cancelReads();
    this.loadedShopId = targetShopId;
    this.loading.set(true);
    this.errorKey.set(null);
    this.logoErrorKey.set(null);
    this.saved.set(false);
    this.draft.set(defaultShopInvoiceFormat(targetShopId));
    this.setLogoUrl(null);

    this.activeRead = this.service
      .get(scope, targetShopId)
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.loading.set(false)),
      )
      .subscribe({
        next: (settings) => {
          this.savedSettings.set(settings);
          this.draft.set(settings);
          this.previewKind.set(settings.defaultPrintMode ?? 'Normal');
          if (settings.hasLogo) {
            this.loadLogoBlob(scope, targetShopId);
          }
        },
        error: () => {
          this.errorKey.set('shops.invoiceFormat.errors.loadFailed');
        },
      });
  }

  private loadLogoBlob(scope: ShopScope, targetShopId: string): void {
    this.activeLogoRead?.unsubscribe();
    this.activeLogoRead = this.service
      .fetchLogoObjectUrl(targetShopId, scope, {
        cacheVersion: this.savedSettings()?.logoUpdatedAt ?? null,
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((url) => this.setLogoUrl(url));
  }

  private applyServerLogoMetadata(updated: ShopInvoiceFormatSettingsDto): void {
    this.savedSettings.set(updated);
    this.draft.update((current) => ({
      ...current,
      version: updated.version,
      hasLogo: updated.hasLogo,
      showLogo: updated.showLogo,
      logoUpdatedAt: updated.logoUpdatedAt,
      updatedAt: updated.updatedAt,
    }));
  }

  private handleMutationError(err: { status?: number; error?: unknown }, isLogo: boolean): void {
    const refusal = shopLicenceRefusal(this.shopId(), err.error);
    if (refusal) {
      this.licenceRefused.emit(refusal);
      return;
    }
    const target = isLogo ? this.logoErrorKey : this.errorKey;
    if (err.status === 409) {
      target.set('shops.invoiceFormat.errors.conflict');
      const scope = this.context.scope();
      if (scope?.shopId) {
        this.loadedShopId = null;
        this.load(scope, this.shopId());
      }
      return;
    }
    target.set(
      isLogo ? 'shops.invoiceFormat.errors.logoSaveFailed' : 'shops.invoiceFormat.errors.saveFailed',
    );
  }

  private patchDraft(patch: Partial<ShopInvoiceFormatSettingsDto>): void {
    this.saved.set(false);
    this.draft.update((current) => {
      const next = { ...current, ...patch };
      if (this.draftMode()) {
        this.draftChange.emit(next);
      }
      return next;
    });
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

  private cancelReads(): void {
    this.activeRead?.unsubscribe();
    this.activeLogoRead?.unsubscribe();
  }
}
