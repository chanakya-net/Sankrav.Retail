import { type OnInit, ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { IbButtonDirective } from '@sankrav.retail/ui';
import { TranslocoPipe } from '@jsverse/transloco';
import { LucideArrowLeft, LucideMail, LucideSend, LucideUserPlus } from '@lucide/angular';
import { Store } from '@ngrx/store';

import type { RootState } from '../../../core/state/app.state';
import { InputValidators } from '../../../shared/forms/input-validation';
import { AuthPageShellComponent } from '../components/auth-page-shell.component';
import { RegisterActions } from '../state/register.actions';
import {
  selectRegisterAccepted,
  selectRegisterEmail,
  selectRegisterErrorMessage,
  selectRegisterSubmitting,
} from '../state/register.selectors';

@Component({
  selector: 'app-register-page',
  standalone: true,
  imports: [
    AuthPageShellComponent,
    ReactiveFormsModule,
    RouterLink,
    TranslocoPipe,
    IbButtonDirective,
    LucideArrowLeft,
    LucideMail,
    LucideSend,
    LucideUserPlus,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './register-page.component.html',
  styleUrl: './register-page.component.scss',
})
export class RegisterPageComponent implements OnInit {
  private readonly store = inject(Store<RootState>);

  readonly serverError = this.store.selectSignal(selectRegisterErrorMessage);
  readonly isSubmitting = this.store.selectSignal(selectRegisterSubmitting);
  readonly accepted = this.store.selectSignal(selectRegisterAccepted);
  readonly email = this.store.selectSignal(selectRegisterEmail);
  readonly form = inject(FormBuilder).nonNullable.group({ email: ['', InputValidators.email()] });

  ngOnInit(): void {
    this.store.dispatch(RegisterActions.clearError());
  }

  onSubmit(): void {
    if (this.isSubmitting()) {
      return;
    }
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.store.dispatch(RegisterActions.requested({ email: this.form.controls.email.value.trim() }));
  }

  onResend(): void {
    if (!this.isSubmitting()) {
      this.store.dispatch(RegisterActions.requested({ email: this.email() }));
    }
  }

  onStartOver(): void {
    this.store.dispatch(RegisterActions.reset());
  }

}
