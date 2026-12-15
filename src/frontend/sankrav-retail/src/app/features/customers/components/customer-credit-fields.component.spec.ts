import { Component, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { TestBed } from '@angular/core/testing';
import { TranslocoTestingModule } from '@jsverse/transloco';

import type { LocalizedError } from '../../../core/i18n/api-error-message.service';
import type { CreditPolicyMode } from '../services/customer.service';
import { CustomerCreditFieldsComponent } from './customer-credit-fields.component';

@Component({
  standalone: true,
  imports: [ReactiveFormsModule, CustomerCreditFieldsComponent],
  template: `
    <form [formGroup]="form">
      <app-customer-credit-fields
        [formErrors]="form.errors"
        idPrefix="test-customer"
        errorPrefix="test-overlay"
        [canEditCredit]="canEditCredit()"
        creditPolicyHintKey="customers.creditPolicy.hints.Enforced"
        [localizedError]="localizedError()"
      />
    </form>
  `,
})
class HostComponent {
  readonly canEditCredit = signal(true);
  readonly localizedError = signal<LocalizedError | undefined>(undefined);
  readonly form = new FormGroup({
    creditLimit: new FormControl<number>(5000, { nonNullable: true }),
    creditPolicyMode: new FormControl<CreditPolicyMode>('Enforced', { nonNullable: true }),
    creditTermsDays: new FormControl<number | null>(30),
  });
}

describe('CustomerCreditFieldsComponent', () => {
  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [HostComponent, TranslocoTestingModule.forRoot({ langs: {} })],
    }).compileComponents();
  });

  it('binds controls via ControlContainer and reflects server field errors and staff read-only hints', () => {
    const fixture = TestBed.createComponent(HostComponent);
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;

    const select = root.querySelector<HTMLSelectElement>('[data-testid="credit-policy-select"]');
    expect(select?.value).toBe('Enforced');
    expect(root.querySelector('[data-testid="credit-staff-read-only"]')).toBeNull();

    fixture.componentInstance.canEditCredit.set(false);
    fixture.componentInstance.localizedError.set({
      messageKey: 'error',
      params: {},
      fieldErrors: [{ field: 'creditLimit', messageKey: 'bad', params: {} }],
    });
    fixture.componentInstance.form.setErrors({ enforcedCreditRequiresLimit: true });
    fixture.detectChanges();

    expect(root.querySelector('[data-testid="credit-staff-read-only"]')).not.toBeNull();
    const limitInput = root.querySelector<HTMLInputElement>('input[formcontrolname="creditLimit"]');
    expect(limitInput?.getAttribute('aria-invalid')).toBe('true');
    expect(limitInput?.getAttribute('aria-describedby')).toBe('test-overlay-creditLimit-error');
    expect(root.textContent).toContain('customers.creditPolicy.enforcedNeedsLimit');
  });
});
