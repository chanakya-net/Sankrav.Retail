import { CommonModule } from '@angular/common';
import {
  type OnChanges,
  ChangeDetectionStrategy,
  Component,
  EventEmitter,
  Input,
  Output,
  inject,
  input,
} from '@angular/core';
import { type AbstractControl, FormsModule, type NgModel } from '@angular/forms';
import {
  IbButtonDirective,
  IbKbdComponent,
  IbShortcutRegistryService,
  IbTagComponent,
} from '@sankrav.retail/ui';
import { TranslocoPipe } from '@jsverse/transloco';
import { LucideCheck, LucideInfo, LucidePencil } from '@lucide/angular';

import { MONEY_SCALE, fromScaled, toScaled } from '../../services/offline-money.math';
import type { SalePreviewDto } from '../../../../features/sales/services/sale.models';
import { LocaleMoneyPipe } from '../../../../shared/pipes/locale-money.pipe';

let checkoutSummarySequence = 0;

@Component({
  selector: 'app-cart-checkout-summary',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    CommonModule,
    FormsModule,
    IbButtonDirective,
    IbKbdComponent,
    IbTagComponent,
    LocaleMoneyPipe,
    LucideCheck,
    LucideInfo,
    LucidePencil,
    TranslocoPipe,
  ],
  templateUrl: './cart-checkout-summary.component.html',
  styleUrl: './cart-checkout-summary.component.scss',
})
export class CartCheckoutSummaryComponent implements OnChanges {
  private readonly shortcuts = inject(IbShortcutRegistryService, { optional: true });

  readonly controlPrefix = `checkout-summary-${++checkoutSummarySequence}`;
  readonly submitShortcutKeys: readonly string[] =
    this.shortcuts?.formatCombo('Mod+Enter') ?? ['Ctrl', '↵'];

  settledTotalAmount: number | null = null;

  readonly noGstOnline = input(false);

  @Input() preview: SalePreviewDto | null = null;
  @Input() loading = false;
  @Input() totalAmount = 0;
  @Input() subtotalAmount = 0;
  @Input() totalTaxAmount = 0;
  @Input() totalDiscountAmount = 0;
  @Input() saleDiscountType: 0 | 1 | 2 = 0;
  @Input() saleDiscountValue = 0;
  @Input() isSaleDiscountEligible = false;
  @Input() saleDiscountLimits: {
    isEligible: boolean;
    maxFlat: number;
    maxPercent: number;
  } | null = null;
  @Input() isDiscountEditorOpen = false;
  @Input() instantDiscountTypeOptions: { value: 0 | 1 | 2; labelKey: string }[] = [];
  @Input() saleDiscountError = '';
  @Input() balanceDue = 0;
  @Input() paymentSplitError = '';
  @Input() isSubmitting = false;
  @Input() tradingBlocked = false;
  @Input() cartLength = 0;
  @Input() customerForm: AbstractControl | null = null;
  @Input() paymentForm: AbstractControl | null = null;

  @Output() readonly saleDiscountEditorToggled = new EventEmitter<void>();
  @Output() readonly saleDiscountTypeChanged = new EventEmitter<0 | 1 | 2>();
  @Output() readonly saleDiscountValueChanged = new EventEmitter<number>();
  @Output() readonly submitRequested = new EventEmitter<void>();

  ngOnChanges(): void {
    if (!this.loading) {
      this.settledTotalAmount = this.cartLength ? this.totalAmount : null;
    }
  }

  get formInvalid(): boolean {
    return !!this.customerForm?.invalid || !!this.paymentForm?.invalid;
  }

  get recordedCost(): number | null {
    const lines = this.preview?.lines;
    if (!lines?.length || !lines.every(
      (line): line is typeof line & { economics: NonNullable<typeof line.economics> } => !!line.economics,
    )) {
      return null;
    }
    return lines.reduce((sum, line) => sum + line.economics.economicCost, 0);
  }

  get grossProfit(): number | null {
    if (this.recordedCost === null || !this.preview) {
      return null;
    }
    return this.preview.totalTaxableAmount - this.recordedCost;
  }

  get configuredSaleDiscountPercent(): number | null {
    return this.preview?.configuredSaleRule?.percentage ?? null;
  }

  isDiscountEditorEnabled(): boolean {
    if (this.loading) {
      return false;
    }

    return !this.preview || this.isSaleDiscountEligible;
  }

  get computedSubtotal(): number {
    if (!this.preview) {
      return this.subtotalAmount;
    }

    return fromScaled(
      toScaled(this.preview.totalAmount, MONEY_SCALE) -
        toScaled(this.preview.totalTaxAmount, MONEY_SCALE),
      MONEY_SCALE,
    );
  }

  get subtotalBeforeDiscount(): number {
    if (this.totalDiscountAmount <= 0) {
      return this.computedSubtotal;
    }

    return fromScaled(
      toScaled(this.computedSubtotal, MONEY_SCALE) +
        toScaled(this.totalDiscountAmount, MONEY_SCALE),
      MONEY_SCALE,
    );
  }

  get itemDiscountAmount(): number {
    const lines = this.preview?.lines;
    if (!lines?.length) {
      return 0;
    }

    const paise = lines.reduce(
      (sum, line) => sum + toScaled(Number(line.itemDiscountAmount ?? 0), MONEY_SCALE),
      0n,
    );
    return fromScaled(paise, MONEY_SCALE);
  }

  get itemDiscountBaseAmount(): number {
    const lines = this.preview?.lines;
    if (!lines?.length) {
      return 0;
    }

    const paise = lines.reduce(
      (sum, line) =>
        Number(line.itemDiscountAmount ?? 0) > 0
          ? sum + toScaled(Number(line.preTaxAmountBeforeDiscount ?? 0), MONEY_SCALE)
          : sum,
      0n,
    );
    return fromScaled(paise, MONEY_SCALE);
  }

  get saleDiscountAmount(): number {
    const lines = this.preview?.lines;
    if (!lines?.length) {
      return 0;
    }

    const paise = lines.reduce(
      (sum, line) => sum + toScaled(Number(line.saleDiscountAmount ?? 0), MONEY_SCALE),
      0n,
    );
    return fromScaled(paise, MONEY_SCALE);
  }

  get saleDiscountBaseAmount(): number {
    const eligible = Number(this.preview?.saleLevelEligibleSubtotal ?? 0);
    return Number.isFinite(eligible) && eligible > 0 ? eligible : 0;
  }

  get hasSeparateDiscountBreakdown(): boolean {
    return this.itemDiscountAmount > 0 || this.saleDiscountAmount > 0;
  }

  isSaleDiscountOptionDisabled(optionValue: 0 | 1 | 2): boolean {
    if (optionValue === 0 || !this.preview) {
      return false;
    }

    if (this.saleDiscountLimits) {
      if (!this.saleDiscountLimits.isEligible) {
        return true;
      }

      return optionValue === 1
        ? this.saleDiscountLimits.maxPercent <= 0
        : this.saleDiscountLimits.maxFlat <= 0;
    }

    return !this.isSaleDiscountEligible;
  }

  toggleEditor(): void {
    this.saleDiscountEditorToggled.emit();
  }

  onDiscountTypeChanged(value: 0 | 1 | 2 | null, model?: NgModel): void {
    const nextValue = value ?? 0;
    if (this.isSaleDiscountOptionDisabled(nextValue)) {
      model?.control.setValue(this.saleDiscountType, { emitEvent: false });
      return;
    }

    this.saleDiscountTypeChanged.emit(nextValue);
  }

  onDiscountValueChanged(value: number | null): void {
    this.saleDiscountValueChanged.emit(Number(value ?? 0));
  }

  onSubmit(): void {
    this.submitRequested.emit();
  }
}
