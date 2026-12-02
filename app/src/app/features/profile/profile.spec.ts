import { HttpErrorResponse } from '@angular/common/http';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { AuthService } from '../../core/auth/auth-service';
import { User } from '../../core/models/auth.models';
import { ToastService } from '../../core/notifications/toast-service';
import { UsersApi } from '../../core/users/users-api';
import { buildUser } from '../../../testing/fixtures';
import { Profile } from './profile';

describe('Profile', () => {
  const api = { updateProfile: vi.fn(), uploadPhoto: vi.fn(), removePhoto: vi.fn() };
  const toasts = { success: vi.fn(), error: vi.fn() };
  const user = signal<User | null>(null);
  const auth = { user, updateUser: vi.fn((updated: User) => user.set(updated)) };
  let fixture: ComponentFixture<Profile>;
  let element: HTMLElement;

  beforeEach(() => vi.clearAllMocks());

  async function render(current: User = buildUser()): Promise<void> {
    user.set(current);
    TestBed.configureTestingModule({
      providers: [
        { provide: UsersApi, useValue: api },
        { provide: ToastService, useValue: toasts },
        { provide: AuthService, useValue: auth },
      ],
    });

    fixture = TestBed.createComponent(Profile);
    element = fixture.nativeElement;
    await fixture.whenStable();
  }

  function nameInput(): HTMLInputElement {
    return element.querySelector<HTMLInputElement>('#profile-name')!;
  }

  function saveButton(): HTMLButtonElement {
    return element.querySelector<HTMLButtonElement>('button[type="submit"]')!;
  }

  async function rename(value: string): Promise<void> {
    nameInput().value = value;
    nameInput().dispatchEvent(new Event('input'));
    element.querySelector('form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
  }

  async function choosePhoto(file: File): Promise<void> {
    const picker = element.querySelector<HTMLInputElement>('input[type="file"]')!;
    Object.defineProperty(picker, 'files', { value: [file], configurable: true });
    picker.dispatchEvent(new Event('change'));
    await fixture.whenStable();
  }

  it('shows the account details', async () => {
    await render(buildUser({ role: 'Admin' }));

    expect(nameInput().value).toBe('Jane Doe');
    expect(element.querySelector('.detail-list')?.textContent).toContain('jane@example.com');
    expect(element.querySelector('.detail-list')?.textContent).toContain('Administrator');
  });

  it('has nothing to save until something changes', async () => {
    await render();

    expect(saveButton().disabled).toBe(true);
  });

  it('saves a new name and updates the session', async () => {
    await render();
    const updated = buildUser({ fullName: 'Jane Smith' });
    api.updateProfile.mockReturnValue(of(updated));

    await rename('  Jane Smith ');

    expect(api.updateProfile).toHaveBeenCalledWith('Jane Smith');
    expect(auth.updateUser).toHaveBeenCalledWith(updated);
    expect(toasts.success).toHaveBeenCalledWith('Profile updated.');
    expect(saveButton().disabled).toBe(true);
  });

  it('does not call the API with an empty name', async () => {
    await render();

    await rename('');

    expect(api.updateProfile).not.toHaveBeenCalled();
    expect(element.querySelector('.invalid-feedback')?.textContent).toBe('Full name is required.');
  });

  it('shows a validation error from the API under the field', async () => {
    await render();
    api.updateProfile.mockReturnValue(
      throwError(
        () =>
          new HttpErrorResponse({
            status: 400,
            error: {
              title: 'One or more validation errors occurred.',
              errors: { FullName: ['Name is not allowed.'] },
            },
          }),
      ),
    );

    await rename('Jane Smith');

    expect(element.querySelector('.invalid-feedback')?.textContent).toBe('Name is not allowed.');
    expect(toasts.error).not.toHaveBeenCalled();
  });

  it('reports other failures in a toast', async () => {
    await render();
    api.updateProfile.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 0 })));

    await rename('Jane Smith');

    expect(toasts.error).toHaveBeenCalledWith(expect.stringContaining('Cannot reach the server'));
  });

  it('uploads a photo and shows it', async () => {
    await render();
    const photo = new File([new Uint8Array(8)], 'me.png', { type: 'image/png' });
    api.uploadPhoto.mockReturnValue(of(buildUser({ photoVersion: 'v1' })));

    await choosePhoto(photo);

    expect(api.uploadPhoto).toHaveBeenCalledWith('user-1', photo);
    expect(auth.updateUser).toHaveBeenCalledWith(expect.objectContaining({ photoVersion: 'v1' }));
    expect(toasts.success).toHaveBeenCalledWith('Photo updated.');
    expect(element.querySelector('app-photo-editor img')).not.toBeNull();
  });

  it('does not upload a file the browser already knows is not a supported image', async () => {
    await render();

    await choosePhoto(new File([new Uint8Array(8)], 'cv.pdf', { type: 'application/pdf' }));

    expect(api.uploadPhoto).not.toHaveBeenCalled();
  });

  it('reports why the API rejected a photo', async () => {
    await render();
    api.uploadPhoto.mockReturnValue(
      throwError(
        () =>
          new HttpErrorResponse({
            status: 400,
            error: {
              title: 'One or more validation errors occurred.',
              errors: { Photo: ['The photo must be a JPEG, PNG or WebP image.'] },
            },
          }),
      ),
    );

    await choosePhoto(new File([new Uint8Array(8)], 'fake.png', { type: 'image/png' }));

    expect(toasts.error).toHaveBeenCalledWith('The photo must be a JPEG, PNG or WebP image.');
    expect(auth.updateUser).not.toHaveBeenCalled();
  });

  it('removes the photo', async () => {
    await render(buildUser({ photoVersion: 'v1' }));
    api.removePhoto.mockReturnValue(of(buildUser({ photoVersion: null })));

    const remove = Array.from(element.querySelectorAll('button')).find(
      (button) => button.textContent!.trim() === 'Remove',
    )!;
    remove.click();
    await fixture.whenStable();

    expect(api.removePhoto).toHaveBeenCalledWith('user-1');
    expect(toasts.success).toHaveBeenCalledWith('Photo removed.');
    expect(element.querySelector('app-photo-editor img')).toBeNull();
  });
});
