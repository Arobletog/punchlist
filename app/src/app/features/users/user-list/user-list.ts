import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { AuthService } from '../../../core/auth/auth-service';
import { ApiError, describeApiError, toApiError } from '../../../core/http/api-error';
import { USER_ROLE_LABELS, UpdateUserRequest, User } from '../../../core/models/auth.models';
import { ToastService } from '../../../core/notifications/toast-service';
import { photoUrl } from '../../../core/users/photo';
import { Avatar } from '../../../shared/ui/avatar';
import { ConfirmDialog } from '../../../shared/ui/confirm-dialog';
import { UsersStore } from '../data/users-store';
import { UserFormDialog } from '../user-form-dialog/user-form-dialog';

/** User administration page: orchestrates the store, the dialogs and user feedback. */
@Component({
  selector: 'app-user-list',
  imports: [DatePipe, Avatar, UserFormDialog, ConfirmDialog],
  providers: [UsersStore],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './user-list.html',
})
export class UserList {
  private readonly auth = inject(AuthService);
  private readonly toasts = inject(ToastService);
  protected readonly store = inject(UsersStore);

  protected readonly roleLabels = USER_ROLE_LABELS;
  protected readonly photoUrl = photoUrl;
  protected readonly currentUserId = computed(() => this.auth.user()?.id ?? null);
  protected readonly search = signal('');

  /** `undefined`: form closed. `null`: creating. An id: editing that user. */
  private readonly editingId = signal<string | null | undefined>(undefined);
  protected readonly formOpen = computed(() => this.editingId() !== undefined);

  /** Read from the store rather than kept as a copy, so the dialog shows a photo as soon as it changes. */
  protected readonly editing = computed(
    () => this.store.users().find((user) => user.id === this.editingId()) ?? null,
  );

  protected readonly saving = signal(false);
  protected readonly photoBusy = signal(false);
  protected readonly saveError = signal<ApiError | null>(null);

  protected readonly pendingDelete = signal<User | null>(null);
  protected readonly deleting = signal(false);

  protected readonly visibleUsers = computed(() => {
    const term = this.search().trim().toLowerCase();

    return this.store
      .users()
      .filter(
        (user) =>
          term === '' ||
          user.fullName.toLowerCase().includes(term) ||
          user.email.toLowerCase().includes(term),
      );
  });

  constructor() {
    void this.store.load();
  }

  protected openCreate(): void {
    this.saveError.set(null);
    this.editingId.set(null);
  }

  protected openEdit(user: User): void {
    this.saveError.set(null);
    this.editingId.set(user.id);
  }

  protected closeForm(): void {
    this.editingId.set(undefined);
  }

  protected async save(request: UpdateUserRequest): Promise<void> {
    const user = this.editing();

    this.saving.set(true);
    this.saveError.set(null);

    try {
      if (user) {
        const updated = await this.store.update(user.id, request);

        this.auth.updateUser(updated);
        // A confirmation email only goes out when the address itself changed.
        this.toasts.success(
          updated.email === user.email
            ? 'User updated.'
            : `User updated. A confirmation email was sent to ${updated.email}.`,
        );
      } else {
        const { email, fullName, role, password } = request;

        await this.store.create({ email, fullName, role, password: password ?? '' });
        this.toasts.success(`User created. A confirmation email was sent to ${email}.`);
      }

      this.closeForm();
    } catch (error) {
      this.saveError.set(toApiError(error));
    } finally {
      this.saving.set(false);
    }
  }

  protected changePhoto(file: File | null): Promise<void> {
    const user = this.editing();

    if (!user) {
      return Promise.resolve();
    }

    return this.runPhotoChange(
      file ? this.store.uploadPhoto(user.id, file) : this.store.removePhoto(user.id),
      file ? 'Photo updated.' : 'Photo removed.',
    );
  }

  protected async confirmDelete(): Promise<void> {
    const user = this.pendingDelete();

    if (!user) {
      return;
    }

    this.deleting.set(true);

    try {
      await this.store.remove(user.id);
      this.toasts.success('User deleted.');
    } catch (error) {
      this.toasts.error(toApiError(error).message);
    } finally {
      this.deleting.set(false);
      this.pendingDelete.set(null);
    }
  }

  protected cancelDelete(): void {
    if (!this.deleting()) {
      this.pendingDelete.set(null);
    }
  }

  private async runPhotoChange(change: Promise<User>, successMessage: string): Promise<void> {
    this.photoBusy.set(true);

    try {
      // Keeps the navigation bar in sync when administrators change their own photo here.
      this.auth.updateUser(await change);
      this.toasts.success(successMessage);
    } catch (error) {
      this.toasts.error(describeApiError(error));
    } finally {
      this.photoBusy.set(false);
    }
  }
}
