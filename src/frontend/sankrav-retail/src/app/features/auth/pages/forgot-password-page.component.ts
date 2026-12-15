import { type OnInit, ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { IbButtonDirective } from '@sankrav.retail/ui';
import { TranslocoPipe } from '@jsverse/transloco';
import { LucideArrowLeft, LucideSend } from '@lucide/angular';
import { Store } from '@ngrx/store';

import { AuthService } from '../../../core/auth/auth.service';
import type { RootState } from '../../../core/state/app.state';
import { AuthPageShellComponent } from '../components/auth-page-shell.component';

@Component({
  selector: 'app-forgot-password-page',
  standalone: true,
  imports: [
    AuthPageShellComponent,
    ReactiveFormsModule,
    RouterLink,
    TranslocoPipe,
    IbButtonDirective,
    LucideArrowLeft,
    LucideSend,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './forgot-password-page.component.html',
  styleUrl: './forgot-password-page.component.scss',
})
export class ForgotPasswordPageComponent implements OnInit {
  private readonly authService = inject(AuthService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly store = inject(Store<RootState>);
  private readonly destroyRef = inject(DestroyRef);

  readonly isLoading = this.store.selectSignal((state) => state.httpUi.pendingRequests > 0);

  readonly successMessage = signal<string | null>(null);
  readonly errorMessage = signal<string | null>(null);

  readonly form = this.formBuilder.nonNullable.group({
    email: ['', [Validators.required, Validators.email]],
  });

  ngOnInit(): void {
    this.form.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => {
      this.successMessage.set(null);
      this.errorMessage.set(null);
    });
  }

  onSubmit(): void {
    const email = this.form.controls.email.value.trim();
    this.form.controls.email.setValue(email, { emitEvent: false });

    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.successMessage.set(null);
    this.errorMessage.set(null);

    this.authService
      .requestPasswordReset(email)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.form.controls.email.setValue('', { emitEvent: false });
          this.form.markAsPristine();
          this.form.markAsUntouched();
          this.successMessage.set('auth.forgotPassword.successMessage');
        },
        error: (error: { status?: number }) => {
          this.successMessage.set(null);
          if (error.status === 503) {
            this.errorMessage.set('identity.deliveryUnavailable');
          } else if (error.status === 429) {
            this.errorMessage.set('auth.forgotPassword.rateLimitMessage');
          } else {
            this.errorMessage.set('auth.forgotPassword.errorMessage');
          }
        },
      });
  }
}
