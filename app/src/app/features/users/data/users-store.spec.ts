import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { UsersApi } from '../../../core/users/users-api';
import { buildUser } from '../../../../testing/fixtures';
import { UsersStore, sortUsers } from './users-store';

describe('UsersStore', () => {
  const api = {
    list: vi.fn(),
    create: vi.fn(),
    update: vi.fn(),
    delete: vi.fn(),
    uploadPhoto: vi.fn(),
    removePhoto: vi.fn(),
  };
  let store: UsersStore;

  const ann = buildUser({ id: 'ann', fullName: 'Ann', email: 'ann@example.com' });
  const zoe = buildUser({ id: 'zoe', fullName: 'Zoe', email: 'zoe@example.com' });

  beforeEach(() => {
    vi.resetAllMocks();
    TestBed.configureTestingModule({
      providers: [UsersStore, { provide: UsersApi, useValue: api }],
    });
    store = TestBed.inject(UsersStore);
  });

  async function loadWith(...users: ReturnType<typeof buildUser>[]): Promise<void> {
    api.list.mockReturnValue(of(users));
    await store.load();
  }

  it('is loading until the first load finishes', async () => {
    expect(store.loading()).toBe(true);

    await loadWith(zoe, ann);

    expect(store.loading()).toBe(false);
    expect(store.users().map((user) => user.fullName)).toEqual(['Ann', 'Zoe']);
  });

  it('keeps the error message when loading fails, and clears it on a successful retry', async () => {
    api.list.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 0 })));
    await store.load();
    expect(store.loadError()).toContain('Cannot reach the server');
    expect(store.users()).toEqual([]);

    await loadWith(ann);
    expect(store.loadError()).toBeNull();
  });

  it('adds a created user in alphabetical position', async () => {
    await loadWith(ann, zoe);
    const mia = buildUser({ id: 'mia', fullName: 'Mia', email: 'mia@example.com' });
    api.create.mockReturnValue(of(mia));

    const created = await store.create({
      email: mia.email,
      fullName: 'Mia',
      password: 'Secret123',
      role: 'User',
    });

    expect(created).toBe(mia);
    expect(store.users().map((user) => user.fullName)).toEqual(['Ann', 'Mia', 'Zoe']);
  });

  it('replaces an updated user and re-sorts the list', async () => {
    await loadWith(ann, zoe);
    api.update.mockReturnValue(of({ ...ann, fullName: 'Zzz Ann' }));

    await store.update('ann', {
      email: ann.email,
      fullName: 'Zzz Ann',
      role: 'User',
      password: null,
    });

    expect(api.update).toHaveBeenCalledWith(
      'ann',
      expect.objectContaining({ fullName: 'Zzz Ann' }),
    );
    expect(store.users().map((user) => user.fullName)).toEqual(['Zoe', 'Zzz Ann']);
  });

  it('reflects an uploaded and a removed photo', async () => {
    await loadWith(ann);
    const photo = new File([new Uint8Array(4)], 'ann.png', { type: 'image/png' });
    api.uploadPhoto.mockReturnValue(of({ ...ann, photoVersion: 'v1' }));
    api.removePhoto.mockReturnValue(of({ ...ann, photoVersion: null }));

    await store.uploadPhoto('ann', photo);
    expect(api.uploadPhoto).toHaveBeenCalledWith('ann', photo);
    expect(store.users()[0].photoVersion).toBe('v1');

    await store.removePhoto('ann');
    expect(store.users()[0].photoVersion).toBeNull();
  });

  it('removes a deleted user', async () => {
    await loadWith(ann, zoe);
    api.delete.mockReturnValue(of(undefined));

    await store.remove('ann');

    expect(store.users()).toEqual([zoe]);
  });

  it('leaves the list untouched when a change fails, and lets the caller handle the error', async () => {
    await loadWith(ann, zoe);
    api.delete.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 409 })));

    await expect(store.remove('ann')).rejects.toBeInstanceOf(HttpErrorResponse);

    expect(store.users()).toEqual([ann, zoe]);
  });
});

describe('sortUsers', () => {
  it('orders by name, then by email, without changing the input', () => {
    const input = [
      buildUser({ fullName: 'Sam', email: 'sam.b@example.com' }),
      buildUser({ fullName: 'Ann', email: 'ann@example.com' }),
      buildUser({ fullName: 'Sam', email: 'sam.a@example.com' }),
    ];

    const sorted = sortUsers(input);

    expect(sorted.map((user) => user.email)).toEqual([
      'ann@example.com',
      'sam.a@example.com',
      'sam.b@example.com',
    ]);
    expect(input[0].email).toBe('sam.b@example.com');
  });
});
