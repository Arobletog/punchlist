import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import {
  AbstractControl,
  FormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
  Validators,
} from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../../core/auth/auth-service';
import { toApiError } from '../../../core/http/api-error';
import { PASSWORD_VALIDATORS, controlError } from '../../../shared/forms/control-error';
import { AuthLayout } from '../../../shared/ui/auth-layout';

/** Landing page of the link in the reset email: `/reset-password?userId=…&token=…`. */
@Component({
  selector: 'app-reset-password',
  imports: [ReactiveFormsModule, RouterLink, AuthLayout],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './reset-password.html',
})
export class ResetPassword {
  private readonly auth = inject(AuthService);

  /** Bound from the query parameters of the emailed link. */
  readonly userId = input<string>();
  readonly token = input<string>();

  protected readonly submitting = signal(false);
  protected readonly done = signal(false);
  protected readonly passwordVisible = signal(false);
  protected readonly controlError = controlError;

  /** A link that cannot work: opened without its parameters, or refused by the API. */
  protected readonly linkProblem = signal<string | null>(null);

  /** Anything else that went wrong (no connection, a server error): the link may still be fine. */
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly incomplete = computed(() => !this.userId() || !this.token());

  protected readonly form = inject(FormBuilder).nonNullable.group(
    {
      newPassword: ['', PASSWORD_VALIDATORS],
      confirmPassword: ['', Validators.required],
    },
    { validators: passwordsMatch },
  );

  protected submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const userId = this.userId();
    const token = this.token();

    if (!userId || !token) {
      return;
    }

    this.submitting.set(true);
    this.errorMessage.set(null);

    this.auth.resetPassword(userId, token, this.form.getRawValue().newPassword).subscribe({
      next: () => this.done.set(true),
      error: (error: unknown) => {
        const apiError = toApiError(error);

        // A problem with the password goes under the field, a refused link replaces the form, and
        // anything else is shown above the form so the user can simply try again.
        if (apiError.fieldErrors['newPassword']) {
          this.form.controls.newPassword.setErrors({ server: apiError.fieldErrors['newPassword'] });
        } else if (apiError.fieldErrors['token']) {
          this.linkProblem.set(apiError.fieldErrors['token']);
        } else {
          this.errorMessage.set(apiError.message);
        }

        this.submitting.set(false);
      },
    });
  }
}

/** Typing the password twice only helps if the two are compared. */
function passwordsMatch(group: AbstractControl): ValidationErrors | null {
  const confirm = group.get('confirmPassword');

  if (!confirm) {
    return null;
  }

  const mismatch = confirm.value !== '' && confirm.value !== group.get('newPassword')?.value;
  const { mismatch: _previous, ...others } = confirm.errors ?? {};
  const errors = mismatch ? { ...others, mismatch: true } : others;

  confirm.setErrors(Object.keys(errors).length > 0 ? errors : null);

  return null;
}
