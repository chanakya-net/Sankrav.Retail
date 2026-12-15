import { type OnInit, ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { IbButtonDirective } from '@sankrav.retail/ui';
import { TranslocoPipe } from '@jsverse/transloco';
import { LucideArrowLeft, LucideEye, LucideEyeOff, LucideKeyRound } from '@lucide/angular';
import { Store } from '@ngrx/store';

import type { ApiErrorPayload } from '../../../core/auth/auth.models';
import { AuthService } from '../../../core/auth/auth.service';
import type { RootState } from '../../../core/state/app.state';
import { InputValidators } from '../../../shared/forms/input-validation';
import { AuthPageShellComponent } from '../components/auth-page-shell.component';

@Component({
  selector: 'app-reset-password-page',
  standalone: true,
  imports: [
    AuthPageShellComponent,
    ReactiveFormsModule,
    RouterLink,
    TranslocoPipe,
    IbButtonDirective,
    LucideArrowLeft,
    LucideEye,
    LucideEyeOff,
    LucideKeyRound,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './reset-password-page.component.html',
  styleUrl: './reset-password-page.component.scss',
})
export class ResetPasswordPageComponent implements OnInit {
  private readonly authService = inject(AuthService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(FormBuilder);
  private readonly store = inject(Store<RootState>);
  private readonly destroyRef = inject(DestroyRef);

  readonly isLoading = this.store.selectSignal((state) => state.httpUi.pendingRequests > 0);

  readonly showPassword = signal(false);
  readonly showConfirmPassword = signal(false);
  readonly errorMessage = signal<string | null>(null);
  private readonly resetEmail = signal<string | null>(null);
  private readonly resetToken = signal<string | null>(null);
  private readonly linkValid = signal(true);
  readonly canSubmit = computed(() => !!this.resetEmail() && !!this.resetToken() && this.linkValid());

  readonly form = this.formBuilder.nonNullable.group(
    {
      password: ['', InputValidators.password()],
      confirmPassword: ['', InputValidators.password()],
    },
    { validators: InputValidators.fieldsMatch('password', 'confirmPassword', 'passwordMismatch') },
  );

  ngOnInit(): void {
    const queryParamMap = this.route.snapshot.queryParamMap;
    const email = queryParamMap.get('email')?.trim() ?? '';
    const token = queryParamMap.get('token')?.trim() ?? '';

    this.resetEmail.set(email || null);
    this.resetToken.set(token || null);

    if (!email || !token) {
      this.invalidateLink();
    }
  }

  togglePasswordVisibility(): void {
    this.showPassword.update((visible) => !visible);
  }

  toggleConfirmPasswordVisibility(): void {
    this.showConfirmPassword.update((visible) => !visible);
  }

  onSubmit(): void {
    const email = this.resetEmail();
    const token = this.resetToken();
    if (!this.canSubmit() || this.form.invalid || !email || !token) {
      this.form.markAllAsTouched();
      return;
    }

    this.errorMessage.set(null);

    this.authService
      .resetPassword(email, token, this.form.controls.password.value)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          void this.router.navigate(['/login'], {
            queryParams: { passwordReset: 'success' },
          });
        },
        error: (error: { status?: number; error?: ApiErrorPayload }) => {
          if (error.status === 429) {
            this.errorMessage.set('auth.resetPassword.rateLimitMessage');
            return;
          }

          if (error.status === 401 || error.error?.title === 'Auth.InvalidPasswordResetToken') {
            this.invalidateLink();
            return;
          }

          this.errorMessage.set('auth.resetPassword.invalidLinkMessage');
        },
      });
  }


  private invalidateLink(): void {
    this.linkValid.set(false);
    this.errorMessage.set('auth.resetPassword.invalidLinkMessage');
  }
}
