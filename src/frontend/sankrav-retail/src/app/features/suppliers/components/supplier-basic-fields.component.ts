import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { type AbstractControl, type FormGroup, ReactiveFormsModule } from '@angular/forms';
import { TranslocoPipe } from '@jsverse/transloco';

@Component({
  selector: 'app-supplier-basic-fields',
  standalone: true,
  imports: [ReactiveFormsModule, TranslocoPipe],
  templateUrl: './supplier-basic-fields.component.html',
  styles: ':host { display: contents; }',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SupplierBasicFieldsComponent {
  readonly form = input.required<FormGroup>();
  readonly phoneRequired = input(false);

  control(name: string): AbstractControl | null {
    return this.form().get(name);
  }
}
