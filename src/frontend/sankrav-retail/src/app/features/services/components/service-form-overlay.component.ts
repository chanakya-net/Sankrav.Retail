import {
  type OnInit,
  ChangeDetectionStrategy,
  ChangeDetectorRef,
  Component,
  DestroyRef,
  EventEmitter,
  Input,
  Output,
  inject,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { TranslocoPipe } from '@jsverse/transloco';
import { LucideCheck, LucidePlus } from '@lucide/angular';
import { IbButtonDirective, IbDialogComponent, IbErrorBannerComponent } from '@sankrav.retail/ui';

import { InputValidators } from '../../../shared/forms/input-validation';
import { GstClassificationFieldsComponent } from '../../../shared/gst/gst-classification-fields.component';
import {
  bindGstClassificationControls,
  gstClassificationValidator,
} from '../../../shared/gst/gst-classification-form';
import { type GstSupplyClass, normalizeSupplyClass } from '../../../shared/gst/gst-supply-class';
import { ShopGstCatalogueContextService } from '../../../shared/gst/shop-gst-catalogue-context.service';
import { hasProblemCode } from '../../../shared/utils/problem-code.util';
import { nullableTrimmed } from '../../../shared/utils/string.util';
import { DefinitionAccessNoticeComponent } from '../../billing/status/definition-access-notice.component';
import { OperatingAccessHintService } from '../../billing/status/operating-access-hint.service';
import {
  fillFromPickedHsnSuggestion,
  fillUntouchedFromHsnSuggestion,
} from '../../inventory/components/hsn-suggestion-popup/hsn-suggestion-form';
import { HsnSuggestionPopupComponent } from '../../inventory/components/hsn-suggestion-popup/hsn-suggestion-popup.component';
import { HsnSuggestionLookupService } from '../../inventory/services/hsn-suggestion-lookup.service';
import type { HsnSuggestion } from '../../inventory/services/inventory.models';
import type { Service } from '../services/service.models';
import { ServiceService } from '../services/service.service';

@Component({
  selector: 'app-service-form-overlay',
  standalone: true,
  imports: [
    DefinitionAccessNoticeComponent,
    ReactiveFormsModule,
    IbButtonDirective,
    IbDialogComponent,
    IbErrorBannerComponent,
    LucideCheck,
    LucidePlus,
    GstClassificationFieldsComponent,
    HsnSuggestionPopupComponent,
    TranslocoPipe,
  ],
  providers: [HsnSuggestionLookupService],
  templateUrl: './service-form-overlay.component.html',
  styleUrl: './service-form-overlay.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ServiceFormOverlayComponent implements OnInit {
  readonly definitionAccess = inject(OperatingAccessHintService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly serviceService = inject(ServiceService);
  readonly hsnLookup = inject(HsnSuggestionLookupService);
  readonly gstContext = inject(ShopGstCatalogueContextService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly cdr = inject(ChangeDetectorRef);

  readonly isSubmitting = signal(false);
  readonly serverError = signal('');

  @Input() service?: Service;
  @Output() readonly closeRequested = new EventEmitter<void>();
  @Output() readonly saved = new EventEmitter<void>();

  readonly form = this.formBuilder.nonNullable.group(
    {
      name: ['', InputValidators.requiredText(180)],
      description: ['', InputValidators.optionalText(1000)],
      price: [0, InputValidators.positiveNumber()],
      taxIncluded: [true],
      supplyClass: this.formBuilder.nonNullable.control<GstSupplyClass>('Taxable'),
      taxRatePercent: [0, InputValidators.percentage()],
      hsnCode: ['', InputValidators.hsnSacCode()],
    },
    {
      validators: gstClassificationValidator(this.gstContext.isRegularShop, 'taxRatePercent'),
    },
  );

  get isEdit(): boolean {
    return !!this.service;
  }

  get idPrefix(): 'edit-service' | 'add-service' {
    return this.isEdit ? 'edit-service' : 'add-service';
  }

  constructor() {
    bindGstClassificationControls({
      form: this.form,
      supplyClass: this.form.controls.supplyClass,
      taxRate: this.form.controls.taxRatePercent,
      hsnCode: this.form.controls.hsnCode,
      isRegularShop: this.gstContext.isRegularShop,
      noGst: this.gstContext.noGst,
      destroyRef: this.destroyRef,
    });
    this.form.events.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => {
      this.cdr.markForCheck();
    });
  }

  ngOnInit(): void {
    this.serverError.set('');
    if (!this.service) {
      return;
    }
    this.form.patchValue({
      name: this.service.name,
      description: this.service.description ?? '',
      price: this.service.price,
      taxIncluded: this.service.taxIncluded,
      supplyClass: normalizeSupplyClass(this.service.supplyClass),
      taxRatePercent: this.service.taxRatePercent,
      hsnCode: this.service.hsnCode ?? '',
    });
  }

  onClose(): void {
    if (this.isSubmitting()) {
      return;
    }
    this.closeRequested.emit();
  }

  onNameBlur(): void {
    void this.lookupHsn();
  }

  onHsnSuggestionPicked(suggestion: HsnSuggestion): void {
    if (!this.gstContext.salesHsnLookupContext()) return;
    fillFromPickedHsnSuggestion(
      suggestion,
      this.form.controls.hsnCode,
      this.form.controls.taxRatePercent,
      this.form.controls.supplyClass,
    );
  }

  async onSubmit(): Promise<void> {
    if (this.isSubmitting() || (!this.isEdit && this.definitionAccess.blockingMessage())) {
      return;
    }

    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const scope = this.definitionAccess.scope();
    this.isSubmitting.set(true);
    this.serverError.set('');

    if (this.service) {
      this.submitUpdate(this.service.serviceId);
      return;
    }

    this.submitAdd(scope);
  }

  private submitAdd(scope: ReturnType<OperatingAccessHintService['scope']>): void {
    this.serviceService
      .addService({
        name: this.form.controls.name.value.trim(),
        description: nullableTrimmed(this.form.controls.description.value),
        price: Number(this.form.controls.price.value),
        hsnCode: this.gstContext.noGst() ? null : nullableTrimmed(this.form.controls.hsnCode.value),
        supplyClass: this.gstContext.noGst() ? 'Taxable' : this.form.controls.supplyClass.value,
        taxRatePercent: this.gstContext.noGst() ? 0 : Number(this.form.controls.taxRatePercent.value),
        taxIncluded: !this.gstContext.noGst() && this.form.controls.taxIncluded.value,
        isActive: true,
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.isSubmitting.set(false);
          if (scope !== this.definitionAccess.scope()) {
            return;
          }
          this.saved.emit();
          this.closeRequested.emit();
        },
        error: (error: unknown) => {
          this.serverError.set(
            this.definitionAccess.creationError(error, scope, this.resolveSaveError(error)) ?? '',
          );
          this.isSubmitting.set(false);
        },
      });
  }

  private submitUpdate(serviceId: string): void {
    this.serviceService
      .updateService(serviceId, {
        name: this.form.controls.name.value.trim(),
        description: nullableTrimmed(this.form.controls.description.value),
        price: Number(this.form.controls.price.value),
        ...(this.gstContext.noGst()
          ? {}
          : {
              hsnCode: nullableTrimmed(this.form.controls.hsnCode.value),
              supplyClass: this.form.controls.supplyClass.value,
              taxRatePercent: Number(this.form.controls.taxRatePercent.value),
              taxIncluded: this.form.controls.taxIncluded.value,
            }),
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.saved.emit();
          this.closeRequested.emit();
          this.isSubmitting.set(false);
        },
        error: (error: unknown) => {
          this.serverError.set(this.resolveSaveError(error));
          this.isSubmitting.set(false);
        },
      });
  }

  private resolveSaveError(error: unknown): string {
    if (hasProblemCode(error, 'Service.SupplyClassInvalid')) {
      return 'errors.service.supplyClassInvalid';
    }
    if (hasProblemCode(error, 'Service.HsnCodeInvalid')) {
      return 'services.validation.hsnSacPattern';
    }
    return 'services.saveFailed';
  }

  private async lookupHsn(): Promise<void> {
    const profile = this.gstContext.salesHsnLookupContext();
    const name = this.form.controls.name.value;
    const only = await this.hsnLookup.lookup(name);
    if (
      only &&
      profile === this.gstContext.salesHsnLookupContext() &&
      name === this.form.controls.name.value
    ) {
      fillUntouchedFromHsnSuggestion(
        only,
        this.form.controls.hsnCode,
        this.form.controls.taxRatePercent,
        this.form.controls.supplyClass,
      );
    }
  }
}
