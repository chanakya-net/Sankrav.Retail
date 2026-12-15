import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import {
  ControlContainer,
  type FormControl,
  FormGroupDirective,
  ReactiveFormsModule,
  type ValidationErrors,
} from '@angular/forms';
import { TranslocoPipe } from '@jsverse/transloco';

export interface SupplierBasicControls {
  readonly name: FormControl<string>;
  readonly contactPersonName: FormControl<string>;
  readonly contactPersonPhone: FormControl<string>;
  readonly address: FormControl<string>;
  readonly city: FormControl<string>;
  readonly pin: FormControl<string>;
}

@Component({
  selector: 'app-supplier-basic-fields',
  standalone: true,
  imports: [ReactiveFormsModule, TranslocoPipe],
  viewProviders: [{ provide: ControlContainer, useExisting: FormGroupDirective }],
  templateUrl: './supplier-basic-fields.component.html',
  styles: ':host { display: contents; }',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SupplierBasicFieldsComponent {
  readonly controls = input.required<SupplierBasicControls>();
  readonly formErrors = input<ValidationErrors | null>(null);
  readonly phoneRequired = input(false);
}
