import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  input,
  output,
} from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ApiError } from '../../../core/http/api-error';
import {
  USER_ROLES,
  USER_ROLE_LABELS,
  UpdateUserRequest,
  User,
  UserRole,
} from '../../../core/models/auth.models';
import { photoUrl } from '../../../core/users/photo';
import {
  PASSWORD_RULES,
  PASSWORD_VALIDATORS,
  applyServerErrors,
  controlError,
  formLevelError,
} from '../../../shared/forms/control-error';
import { Modal } from '../../../shared/ui/modal';
import { PhotoEditor } from '../../../shared/ui/photo-editor';

/**
 * Create/edit form for a user, shown in a modal. It only collects and validates input: saving and
 * photo changes are delegated to the parent, and the outcome comes back through the inputs.
 */
@Component({
  selector: 'app-user-form-dialog',
  imports: [ReactiveFormsModule, Modal, PhotoEditor],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './user-form-dialog.html',
})
export class UserFormDialog {
  /** The user being edited, or null to create a new one. */
  readonly user = input<User | null>(null);

  /** True when the administrator is editing their own account: their role is then locked. */
  readonly isSelf = input(false);
  readonly saving = input(false);
  readonly photoBusy = input(false);
  readonly error = input<ApiError | null>(null);

  /** For a new user the password is always set; for an existing one, null keeps the current password. */
  readonly saved = output<UpdateUserRequest>();
  readonly photoSelected = output<File>();
  readonly photoRemoved = output<void>();
  readonly cancelled = output<void>();

  protected readonly roles = USER_ROLES;
  protected readonly roleLabels = USER_ROLE_LABELS;
  protected readonly controlError = controlError;
  protected readonly isEdit = computed(() => this.user() !== null);
  protected readonly photo = computed(() => photoUrl(this.user()));

  protected readonly form = inject(FormBuilder).nonNullable.group({
    fullName: ['', [Validators.required, Validators.maxLength(100)]],
    email: ['', [Validators.required, Validators.email, Validators.maxLength(256)]],
    role: ['User' as UserRole],
    password: [''],
  });

  /** Which user the form currently shows, so a photo change does not wipe what was being typed. */
  private loadedUserId: string | null | undefined;

  protected readonly formError = computed(() => formLevelError(this.form.controls, this.error()));

  constructor() {
    effect(() => {
      const user = this.user();
      const userId = user?.id ?? null;

      if (userId === this.loadedUserId) {
        return;
      }

      this.loadedUserId = userId;
      this.form.reset({
        fullName: user?.fullName ?? '',
        email: user?.email ?? '',
        role: user?.role ?? 'User',
        password: '',
      });

      // Required for a new user; optional (but still subject to the policy) when editing.
      this.form.controls.password.setValidators(user ? PASSWORD_RULES : PASSWORD_VALIDATORS);
      this.form.controls.password.updateValueAndValidity();
    });

    effect(() => {
      // The API refuses both: losing the role or waiting on a mistyped address would lock you out.
      if (this.isSelf()) {
        this.form.controls.role.disable();
        this.form.controls.email.disable();
      } else {
        this.form.controls.role.enable();
        this.form.controls.email.enable();
      }
    });

    effect(() => applyServerErrors(this.form.controls, this.error()?.fieldErrors ?? {}));
  }

  protected submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const { fullName, email, role, password } = this.form.getRawValue();

    this.saved.emit({
      fullName: fullName.trim(),
      email: email.trim(),
      role,
      password: password || null,
    });
  }

  protected cancel(): void {
    if (!this.saving()) {
      this.cancelled.emit();
    }
  }
}
