import { AbstractControl, ValidatorFn, Validators } from '@angular/forms';

/** Mirrors the API's password policy: 8 to 100 characters with a lowercase, an uppercase and a digit. */
export const PASSWORD_PATTERN = /^(?=.*[a-z])(?=.*[A-Z])(?=.*\d).+$/;

export const PASSWORD_RULES: ValidatorFn[] = [
  Validators.minLength(8),
  Validators.maxLength(100),
  Validators.pattern(PASSWORD_PATTERN),
];

/** For forms where a password must be given (registration, creating a user). */
export const PASSWORD_VALIDATORS: ValidatorFn[] = [Validators.required, ...PASSWORD_RULES];

/**
 * Returns the message to show under a form control, or null while the control is valid
 * or the user has not interacted with it yet.
 */
export function controlError(control: AbstractControl, label: string): string | null {
  const errors = control.errors;

  if (!errors || !(control.touched || control.dirty)) {
    return null;
  }

  if (errors['server']) {
    return errors['server'] as string;
  }
  if (errors['required']) {
    return `${label} is required.`;
  }
  if (errors['email']) {
    return 'Enter a valid email address.';
  }
  if (errors['minlength']) {
    return `${label} must be at least ${errors['minlength'].requiredLength} characters.`;
  }
  if (errors['maxlength']) {
    return `${label} must be at most ${errors['maxlength'].requiredLength} characters.`;
  }
  if (errors['mismatch']) {
    return 'The two passwords do not match.';
  }
  if (errors['pattern']) {
    return `${label} must include an uppercase letter, a lowercase letter and a digit.`;
  }

  return `${label} is invalid.`;
}

/** Shows validation errors returned by the API under the matching form controls. */
export function applyServerErrors(
  controls: Record<string, AbstractControl>,
  fieldErrors: Record<string, string>,
): void {
  for (const [field, message] of Object.entries(fieldErrors)) {
    const control = controls[field];

    if (control) {
      control.setErrors({ server: message });
      control.markAsTouched();
    }
  }
}

/**
 * The message to show above a form for an API failure, or null when every part of it is already
 * shown under a field. Avoids "One or more validation errors occurred" sitting on top of the
 * message that actually explains the problem.
 */
export function formLevelError(
  controls: Record<string, AbstractControl>,
  error: { message: string; fieldErrors: Record<string, string> } | null,
): string | null {
  if (!error) {
    return null;
  }

  const fields = Object.keys(error.fieldErrors);
  const allShownUnderFields = fields.length > 0 && fields.every((field) => field in controls);

  return allShownUnderFields ? null : error.message;
}
