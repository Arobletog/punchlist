import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../../core/auth/auth-service';
import { describeApiError } from '../../../core/http/api-error';
import { controlError } from '../../../shared/forms/control-error';
import { AuthLayout } from '../../../shared/ui/auth-layout';

/** "I forgot my password": asks for the email and has a reset link sent to it. */
@Component({
  selector: 'app-forgot-password',
  imports: [ReactiveFormsModule, RouterLink, AuthLayout],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './forgot-password.html',
})
export class ForgotPassword {
  private readonly auth = inject(AuthService);

  protected readonly submitting = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly controlError = controlError;

  /** The address the link was requested for; set once the request went through. */
  protected readonly sentTo = signal<string | null>(null);

  protected readonly form = inject(FormBuilder).nonNullable.group({
    // Whoever signed in here last is the likeliest person to be asking.
    email: [this.auth.rememberedUser()?.email ?? '', [Validators.required, Validators.email]],
  });

  protected submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const { email } = this.form.getRawValue();

    this.submitting.set(true);
    this.errorMessage.set(null);

    this.auth.forgotPassword(email).subscribe({
      next: () => this.sentTo.set(email),
      error: (error: unknown) => {
        this.errorMessage.set(describeApiError(error));
        this.submitting.set(false);
      },
    });
  }
}
