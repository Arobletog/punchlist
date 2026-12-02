import { Injectable, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { toApiError } from '../../../core/http/api-error';
import { CreateUserRequest, UpdateUserRequest, User } from '../../../core/models/auth.models';
import { UsersApi } from '../../../core/users/users-api';

/**
 * State of the user administration page. Components read signals and call the methods below; they
 * never touch HttpClient or mutate the list themselves. Provided by the page component, so the
 * state is discarded when the administrator leaves.
 */
@Injectable()
export class UsersStore {
  private readonly api = inject(UsersApi);

  private readonly items = signal<User[]>([]);
  private readonly loadingState = signal(true);
  private readonly loadErrorState = signal<string | null>(null);

  readonly users = this.items.asReadonly();
  readonly loading = this.loadingState.asReadonly();
  readonly loadError = this.loadErrorState.asReadonly();

  async load(): Promise<void> {
    this.loadingState.set(true);
    this.loadErrorState.set(null);

    try {
      this.items.set(sortUsers(await firstValueFrom(this.api.list())));
    } catch (error) {
      this.loadErrorState.set(toApiError(error).message);
    } finally {
      this.loadingState.set(false);
    }
  }

  async create(request: CreateUserRequest): Promise<User> {
    const created = await firstValueFrom(this.api.create(request));

    this.items.update((users) => sortUsers([...users, created]));
    return created;
  }

  async update(id: string, request: UpdateUserRequest): Promise<User> {
    return this.replace(await firstValueFrom(this.api.update(id, request)));
  }

  async uploadPhoto(id: string, photo: File): Promise<User> {
    return this.replace(await firstValueFrom(this.api.uploadPhoto(id, photo)));
  }

  async removePhoto(id: string): Promise<User> {
    return this.replace(await firstValueFrom(this.api.removePhoto(id)));
  }

  async remove(id: string): Promise<void> {
    await firstValueFrom(this.api.delete(id));

    this.items.update((users) => users.filter((user) => user.id !== id));
  }

  private replace(updated: User): User {
    this.items.update((users) =>
      sortUsers(users.map((user) => (user.id === updated.id ? updated : user))),
    );

    return updated;
  }
}

/** Same order as the API: by name, then by email. */
export function sortUsers(users: User[]): User[] {
  return [...users].sort(
    (a, b) => a.fullName.localeCompare(b.fullName) || a.email.localeCompare(b.email),
  );
}
