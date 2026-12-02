import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../../core/auth/auth-service';
import { toApiError } from '../../../core/http/api-error';
import {
  PASSWORD_VALIDATORS,
  applyServerErrors,
  controlError,
  formLevelError,
} from '../../../shared/forms/control-error';
import { AuthLayout } from '../../../shared/ui/auth-layout';

@Component({
  selector: 'app-register',
  imports: [ReactiveFormsModule, RouterLink, AuthLayout],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './register.html',
})
export class Register {
  private readonly auth = inject(AuthService);

  protected readonly submitting = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly controlError = controlError;

  /** Set once the account exists: the page then asks the user to check their inbox. */
  protected readonly registeredEmail = signal<string | null>(null);
  protected readonly resendState = signal<'idle' | 'sending' | 'sent'>('idle');

  protected readonly form = inject(FormBuilder).nonNullable.group({
    fullName: ['', [Validators.required, Validators.maxLength(100)]],
    email: ['', [Validators.required, Validators.email, Validators.maxLength(256)]],
    password: ['', PASSWORD_VALIDATORS],
  });

  protected submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.submitting.set(true);
    this.errorMessage.set(null);

    const { email, fullName, password } = this.form.getRawValue();

    this.auth.register({ email: email.trim(), fullName: fullName.trim(), password }).subscribe({
      next: (user) => this.registeredEmail.set(user.email),
      error: (error: unknown) => {
        const apiError = toApiError(error);

        applyServerErrors(this.form.controls, apiError.fieldErrors);
        this.errorMessage.set(formLevelError(this.form.controls, apiError));
        this.submitting.set(false);
      },
    });
  }

  protected resend(): void {
    const email = this.registeredEmail();

    if (!email || this.resendState() === 'sending') {
      return;
    }

    this.resendState.set('sending');
    this.errorMessage.set(null);

    this.auth.resendConfirmation(email).subscribe({
      next: () => this.resendState.set('sent'),
      error: (error: unknown) => {
        this.resendState.set('idle');
        this.errorMessage.set(toApiError(error).message);
      },
    });
  }
}
