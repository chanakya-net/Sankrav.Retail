import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import {
  ControlContainer,
  FormGroupDirective,
  ReactiveFormsModule,
  type ValidationErrors,
} from '@angular/forms';
import { TranslocoPipe } from '@jsverse/transloco';

import type { LocalizedError } from '../../../core/i18n/api-error-message.service';
import {
  MAX_CREDIT_TERMS_DAYS,
  SELECTABLE_CREDIT_POLICIES,
  creditPolicyLabelKey,
} from '../utils/credit-policy.util';

export const CUSTOMER_CREDIT_POLICY_OPTIONS = SELECTABLE_CREDIT_POLICIES.map((value) => ({
  value,
  label: creditPolicyLabelKey(value),
}));

@Component({
  selector: 'app-customer-credit-fields',
  standalone: true,
  imports: [ReactiveFormsModule, TranslocoPipe],
  viewProviders: [{ provide: ControlContainer, useExisting: FormGroupDirective }],
  templateUrl: './customer-credit-fields.component.html',
  styles: ':host { display: contents; }',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CustomerCreditFieldsComponent {
  readonly formErrors = input<ValidationErrors | null>(null);
  readonly idPrefix = input.required<string>();
  readonly errorPrefix = input.required<string>();
  readonly canEditCredit = input.required<boolean>();
  readonly creditPolicyHintKey = input.required<string>();
  readonly localizedError = input<LocalizedError | undefined>(undefined);

  readonly maxTermsDays = MAX_CREDIT_TERMS_DAYS;
  readonly creditPolicyOptions = CUSTOMER_CREDIT_POLICY_OPTIONS;

  readonly hasCreditLimitError = computed(() =>
    Boolean(this.localizedError()?.fieldErrors.some((error) => error.field === 'creditLimit')),
  );
  readonly hasCreditPolicyError = computed(() =>
    Boolean(this.localizedError()?.fieldErrors.some((error) => error.field === 'creditPolicyMode')),
  );
  readonly hasCreditTermsError = computed(() =>
    Boolean(this.localizedError()?.fieldErrors.some((error) => error.field === 'creditTermsDays')),
  );
}
