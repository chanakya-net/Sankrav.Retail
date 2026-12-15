import {
  type OnInit,
  ChangeDetectionStrategy,
  Component,
  EventEmitter,
  Input,
  Output,
  ViewChild,
  computed,
  inject,
  signal,
} from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { TranslocoPipe } from '@jsverse/transloco';
import { LucideCheck } from '@lucide/angular';
import {
  IbAutocompleteComponent,
  IbButtonDirective,
  IbDialogComponent,
  IbErrorBannerComponent,
} from '@sankrav.retail/ui';
import { filter, take } from 'rxjs/operators';

import { localizedErrorSignal } from '../../../core/i18n/localized-error-signal';
import { InputValidators } from '../../../shared/forms/input-validation';
import { formatLocalIsoDate, parseDateOnlyAsLocalDate } from '../../../shared/utils/date-time.util';
import { nullableTrimmed } from '../../../shared/utils/string.util';
import { OperatingAccessHintService } from '../../billing/status/operating-access-hint.service';
import { TillPendingActionsComponent } from '../../tills/components/till-pending-actions.component';
import { TillPostingFieldsComponent } from '../../tills/components/till-posting-fields.component';
import type { ExpenseCategoryDto } from '../services/expense-category.service';
import {
  expenseGstAmounts,
  expenseGstFromDto,
  expenseGstPayload,
  supportsExpenseGst,
  type ExpenseGstDraft,
} from '../services/expense-gst.models';
import {
  type ExpenseDto,
  EXPENSE_TREATMENT_CHOICES,
  type ExpenseTreatment,
} from '../services/expense.service';
import { ExpensesFacade } from '../state/expenses.facade';
import { ExpenseGstFieldsComponent } from './expense-gst-fields.component';

@Component({
  selector: 'app-expense-form-overlay',
  standalone: true,
  imports: [
    IbAutocompleteComponent,
    ExpenseGstFieldsComponent,
    IbButtonDirective,
    IbDialogComponent,
    IbErrorBannerComponent,
    LucideCheck,
    ReactiveFormsModule,
    TillPendingActionsComponent,
    TillPostingFieldsComponent,
    TranslocoPipe,
  ],
  templateUrl: './expense-form-overlay.component.html',
  styleUrl: './expense-form-overlay.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ExpenseFormOverlayComponent implements OnInit {
  private readonly formBuilder = inject(FormBuilder);
  private readonly expensesFacade = inject(ExpensesFacade);
  readonly access = inject(OperatingAccessHintService);

  private readonly intentId = crypto.randomUUID();

  @Input() expenseId?: string;
  @Input() originalExpense?: ExpenseDto;
  @Output() readonly closeRequested = new EventEmitter<void>();
  @ViewChild(TillPostingFieldsComponent) tillFields!: TillPostingFieldsComponent;

  readonly securityBlocked = computed(
    () => this.access.blockingMessage() === 'billing.status.suspension.enforcedSecurity',
  );
  readonly treatment = signal<ExpenseTreatment>('Unclassified');
  readonly treatmentChoices = EXPENSE_TREATMENT_CHOICES;
  protected readonly gstAllowed = computed(() => supportsExpenseGst(this.treatment()));
  protected readonly gstDraft = signal<ExpenseGstDraft | null>(null);
  protected readonly gstError = signal('');

  readonly categories = toSignal(this.expensesFacade.categories$, {
    initialValue: [] as readonly ExpenseCategoryDto[],
  });
  readonly selectableCategories = computed(() =>
    this.categories().filter(
      (category) => category.name.trim().toLowerCase() !== 'supplier payments',
    ),
  );
  readonly selectableCategoryNames = computed(() =>
    this.selectableCategories().map((category) => category.name),
  );
  readonly isSubmitting = toSignal(this.expensesFacade.submitting$, { initialValue: false });
  readonly localizedError = localizedErrorSignal(this.expensesFacade.localizedError);
  readonly serverError = toSignal(this.expensesFacade.error$, { initialValue: '' });
  readonly tillError = signal('');
  readonly tillLocked = signal(false);

  readonly form = this.formBuilder.nonNullable.group({
    categoryName: ['', InputValidators.requiredText(100)],
    amount: [0, InputValidators.positiveNumber()],
    paidTo: ['', InputValidators.requiredText(255)],
    description: ['', InputValidators.optionalText(500)],
    expenseDate: [new Date(), [Validators.required]],
  });

  get isCorrection(): boolean {
    return !!this.originalExpense;
  }

  get modePrefix(): 'correct' | 'record' {
    return this.isCorrection ? 'correct' : 'record';
  }

  get overlayErrorPrefix(): string {
    return `${this.modePrefix}-expense-overlay`;
  }

  get tillDirection(): 'MoneyPaid' | 'MoneyReceived' {
    if (!this.originalExpense) {
      return 'MoneyPaid';
    }
    return this.form.controls.amount.value >= this.originalExpense.amount
      ? 'MoneyPaid'
      : 'MoneyReceived';
  }

  constructor() {
    this.expensesFacade.mutationStatus$
      .pipe(
        takeUntilDestroyed(),
        filter((status) => {
          const expected = this.isCorrection ? 'correct-expense' : 'record-expense';
          return status.type === expected && status.succeeded === true;
        }),
        take(1),
      )
      .subscribe(() => {
        this.expensesFacade.clearMutationStatus();
        this.expensesFacade.refreshExpenses();
        this.closeRequested.emit();
      });
  }

  ngOnInit(): void {
    this.expensesFacade.clearError();
    this.expensesFacade.clearMutationStatus();
    this.expensesFacade.loadCategories();

    if (!this.originalExpense) {
      return;
    }

    this.treatment.set(
      this.originalExpense.treatment ??
        (this.originalExpense.supplierLedgerEntryId ? 'SupplierSettlement' : 'Unclassified'),
    );
    if (this.originalExpense.gst) {
      this.gstDraft.set(expenseGstFromDto(this.originalExpense.gst));
    }
    this.form.patchValue({
      categoryName: this.originalExpense.categoryName,
      amount: this.originalExpense.amount,
      paidTo: this.originalExpense.paidTo,
      description: this.originalExpense.description ?? '',
      expenseDate: parseDateOnlyAsLocalDate(this.originalExpense.expenseDate),
    });
  }

  protected changeGst(draft: ExpenseGstDraft | null): void {
    this.gstDraft.set(draft);
    this.gstError.set('');
  }

  selectTreatment(event: Event): void {
    const choice = (event.target as HTMLSelectElement).value;
    if (this.treatmentChoices.some((t) => t === choice)) {
      this.treatment.set(choice as ExpenseTreatment);
    }
  }

  fieldError(field: string) {
    return this.localizedError()?.fieldErrors.find((error) => error.field === field);
  }

  controlInvalid(field: string): boolean {
    const control = this.form.get(field);
    return !!this.fieldError(field) || !!(control?.touched && control.invalid);
  }

  controlDescriptions(field: string, localId?: string): string | undefined {
    const control = this.form.get(field);
    return (
      [
        localId && control?.touched && control.invalid ? localId : '',
        this.fieldError(field) ? `${this.overlayErrorPrefix}-${field}-error` : '',
      ]
        .filter(Boolean)
        .join(' ') || undefined
    );
  }

  expenseDateInputValue(): string {
    const value = this.form.controls.expenseDate.value as Date | string | null;
    if (value instanceof Date && !Number.isNaN(value.getTime())) {
      return formatLocalIsoDate(value);
    }
    return typeof value === 'string' ? value : '';
  }

  onExpenseDateInput(event: Event): void {
    const raw = (event.target as HTMLInputElement).value;
    this.form.controls.expenseDate.setValue(
      raw ? parseDateOnlyAsLocalDate(raw) : (null as unknown as Date),
    );
    this.form.controls.expenseDate.markAsDirty();
  }

  onTillLocked(locked: boolean): void {
    this.tillLocked.set(locked);
    if (locked) {
      this.form.disable({ emitEvent: false });
    } else {
      this.form.enable({ emitEvent: false });
    }
  }

  onClose(): void {
    if (this.tillLocked() || this.isSubmitting()) {
      return;
    }
    this.closeRequested.emit();
  }

  onSubmit(): void {
    const blocked = this.isCorrection ? this.securityBlocked() : !!this.access.blockingMessage();
    if (this.tillLocked() || this.isSubmitting() || blocked) {
      return;
    }
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.expensesFacade.clearError();
    this.expensesFacade.clearMutationStatus();

    const raw = this.form.getRawValue();
    const gst = this.validatedGst(raw);
    if (gst === undefined) {
      return;
    }

    const tillFields = this.collectTillFields(raw.amount);
    if (!tillFields) {
      return;
    }

    this.dispatchExpense(raw, tillFields, gst);
  }

  private collectTillFields(amount: number): Record<string, unknown> | null {
    const tillAmount = this.originalExpense
      ? Math.abs(Math.round(amount * 100) - Math.round(this.originalExpense.amount * 100)) / 100
      : amount;
    try {
      return this.tillFields.fields(tillAmount);
    } catch {
      this.tillError.set('tills.evidenceRequired');
      return null;
    }
  }

  private dispatchExpense(
    raw: ReturnType<ExpenseFormOverlayComponent['form']['getRawValue']>,
    tillFields: Record<string, unknown>,
    gst: ReturnType<typeof expenseGstPayload> | null,
  ): void {
    const commonFields = {
      ...tillFields,
      categoryName: raw.categoryName.trim(),
      amount: raw.amount,
      paidTo: raw.paidTo.trim(),
      description: nullableTrimmed(raw.description),
      expenseDate: this.toIsoDate(raw.expenseDate),
    };

    if (this.originalExpense && this.expenseId) {
      this.expensesFacade.correctExpense(this.expenseId, {
        ...commonFields,
        ...(gst || this.originalExpense.gst ? { gst } : {}),
        ...(this.treatment() === 'SupplierSettlement' ? {} : { treatment: this.treatment() }),
      });
      return;
    }

    this.expensesFacade.recordExpense({
      ...commonFields,
      ...(this.tillFields.context.enabled() || gst ? { operationKey: this.intentId } : {}),
      ...(gst ? { gst } : {}),
      treatment: this.treatment(),
    });
  }

  private validatedGst(raw: { amount: number; expenseDate: Date | string }) {
    const draft = this.gstDraft();
    const gst = draft ? expenseGstPayload(draft) : null;
    if (draft && (!this.gstAllowed() || !gst || gst.billDate > this.toIsoDate(raw.expenseDate))) {
      this.gstError.set(
        this.gstAllowed() ? 'expenseGst.detailsInvalid' : 'expenseGst.treatmentHint',
      );
      return undefined;
    }
    if (
      gst &&
      expenseGstAmounts({ ...gst, cessRatePercent: gst.cessRatePercent ?? 0 })?.total !== raw.amount
    ) {
      this.gstError.set('expenseGst.amountMismatch');
      return undefined;
    }

    return gst;
  }

  private toIsoDate(value: Date | string): string {
    if (typeof value === 'string') {
      return value;
    }
    return formatLocalIsoDate(value);
  }
}
