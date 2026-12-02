import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Observable, firstValueFrom } from 'rxjs';
import { AuthService } from '../../core/auth/auth-service';
import { describeApiError, toApiError } from '../../core/http/api-error';
import { USER_ROLE_LABELS, User } from '../../core/models/auth.models';
import { ToastService } from '../../core/notifications/toast-service';
import { photoUrl } from '../../core/users/photo';
import { UsersApi } from '../../core/users/users-api';
import { applyServerErrors, controlError, formLevelError } from '../../shared/forms/control-error';
import { PhotoEditor } from '../../shared/ui/photo-editor';

/** The signed-in user's own account: photo and name. */
@Component({
  selector: 'app-profile',
  imports: [ReactiveFormsModule, DatePipe, PhotoEditor],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './profile.html',
})
export class Profile {
  private readonly auth = inject(AuthService);
  private readonly api = inject(UsersApi);
  private readonly toasts = inject(ToastService);

  protected readonly user = this.auth.user;
  protected readonly photo = computed(() => photoUrl(this.user()));
  protected readonly roleLabels = USER_ROLE_LABELS;
  protected readonly controlError = controlError;

  protected readonly saving = signal(false);
  protected readonly photoBusy = signal(false);

  protected readonly form = inject(FormBuilder).nonNullable.group({
    fullName: [this.user()?.fullName ?? '', [Validators.required, Validators.maxLength(100)]],
  });

  protected async save(): Promise<void> {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.saving.set(true);

    try {
      const updated = await firstValueFrom(
        this.api.updateProfile(this.form.getRawValue().fullName.trim()),
      );

      this.auth.updateUser(updated);
      this.form.reset({ fullName: updated.fullName });
      this.toasts.success('Profile updated.');
    } catch (error) {
      const apiError = toApiError(error);

      const message = formLevelError(this.form.controls, apiError);

      applyServerErrors(this.form.controls, apiError.fieldErrors);

      if (message) {
        this.toasts.error(message);
      }
    } finally {
      this.saving.set(false);
    }
  }

  protected uploadPhoto(user: User, file: File): Promise<void> {
    return this.changePhoto(this.api.uploadPhoto(user.id, file), 'Photo updated.');
  }

  protected removePhoto(user: User): Promise<void> {
    return this.changePhoto(this.api.removePhoto(user.id), 'Photo removed.');
  }

  private async changePhoto(request: Observable<User>, successMessage: string): Promise<void> {
    this.photoBusy.set(true);

    try {
      this.auth.updateUser(await firstValueFrom(request));
      this.toasts.success(successMessage);
    } catch (error) {
      this.toasts.error(describeApiError(error));
    } finally {
      this.photoBusy.set(false);
    }
  }
}
