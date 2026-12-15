import { Component, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { TestBed } from '@angular/core/testing';
import { TranslocoTestingModule } from '@jsverse/transloco';

import { SupplierBasicFieldsComponent } from './supplier-basic-fields.component';

@Component({
  standalone: true,
  imports: [ReactiveFormsModule, SupplierBasicFieldsComponent],
  template: `
    <form [formGroup]="form">
      <app-supplier-basic-fields
        [controls]="form.controls"
        [formErrors]="form.errors"
        [phoneRequired]="phoneRequired()"
      />
    </form>
  `,
})
class HostComponent {
  readonly phoneRequired = signal(false);
  readonly form = new FormGroup({
    name: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
    contactPersonName: new FormControl('', { nonNullable: true }),
    contactPersonPhone: new FormControl('', { nonNullable: true }),
    address: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
    city: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
    pin: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
  });
}

describe('SupplierBasicFieldsComponent', () => {
  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [HostComponent, TranslocoTestingModule.forRoot({ langs: {} })],
    }).compileComponents();
  });

  it('binds typed controls via ControlContainer and displays field and cross-field phone errors', () => {
    const fixture = TestBed.createComponent(HostComponent);
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;

    fixture.componentInstance.phoneRequired.set(true);
    fixture.componentInstance.form.markAllAsTouched();
    fixture.componentInstance.form.setErrors({ customerPhoneRequired: true });
    fixture.detectChanges();

    const nameInput = root.querySelector<HTMLInputElement>('input[formcontrolname="name"]');
    const phoneInput = root.querySelector<HTMLInputElement>('input[formcontrolname="contactPersonPhone"]');
    expect(nameInput?.getAttribute('aria-invalid')).toBe('true');
    expect(phoneInput?.getAttribute('aria-required')).toBe('true');
    expect(phoneInput?.getAttribute('aria-invalid')).toBe('true');
    expect(root.textContent).toContain('errors.suppliers.nameRequired');
    expect(root.textContent).toContain('parties.createGst.phoneRequired');
  });
});
