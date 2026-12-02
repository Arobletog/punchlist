import { HttpErrorResponse } from '@angular/common/http';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { AuthService } from '../../../core/auth/auth-service';
import { User } from '../../../core/models/auth.models';
import { ToastService } from '../../../core/notifications/toast-service';
import { UsersApi } from '../../../core/users/users-api';
import { buildUser, polyfillDialog } from '../../../../testing/fixtures';
import { UserList } from './user-list';

describe('UserList', () => {
  const api = {
    list: vi.fn(),
    create: vi.fn(),
    update: vi.fn(),
    delete: vi.fn(),
    uploadPhoto: vi.fn(),
    removePhoto: vi.fn(),
  };
  const toasts = { success: vi.fn(), error: vi.fn() };
  const auth = { user: signal<User | null>(null), updateUser: vi.fn() };
  let fixture: ComponentFixture<UserList>;
  let element: HTMLElement;

  const admin = buildUser({
    id: 'admin',
    fullName: 'Ada Admin',
    email: 'ada@example.com',
    role: 'Admin',
  });
  const john = buildUser({ id: 'john', fullName: 'John Roe', email: 'john@example.com' });
  const mia = buildUser({
    id: 'mia',
    fullName: 'Mia Unconfirmed',
    email: 'mia@example.com',
    isEmailConfirmed: false,
  });

  beforeAll(polyfillDialog);

  beforeEach(() => {
    vi.resetAllMocks();
    auth.user.set(admin);
  });

  async function render(users: User[] = [admin, john, mia]): Promise<void> {
    api.list.mockReturnValue(of(users));
    await create();
  }

  async function create(): Promise<void> {
    TestBed.configureTestingModule({
      providers: [
        { provide: UsersApi, useValue: api },
        { provide: ToastService, useValue: toasts },
        { provide: AuthService, useValue: auth },
      ],
    });

    fixture = TestBed.createComponent(UserList);
    element = fixture.nativeElement;
    await fixture.whenStable();
  }

  function rows(): HTMLElement[] {
    return Array.from(element.querySelectorAll<HTMLElement>('.user-row'));
  }

  function names(): string[] {
    return rows().map((row) =>
      row.querySelector('.user-name')!.textContent!.replace('(you)', '').trim(),
    );
  }

  function button(label: string, within: HTMLElement = element): HTMLButtonElement {
    const match = Array.from(within.querySelectorAll('button')).find(
      (candidate) =>
        candidate.textContent!.trim().startsWith(label) ||
        candidate.getAttribute('aria-label') === label,
    );

    if (!match) {
      throw new Error(`No button "${label}"`);
    }

    return match;
  }

  function type(selector: string, value: string): void {
    const input = element.querySelector<HTMLInputElement>(selector)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
  }

  async function click(target: HTMLElement): Promise<void> {
    target.click();
    await fixture.whenStable();
  }

  async function submitForm(): Promise<void> {
    element.querySelector('dialog form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
  }

  it('lists every user with role and confirmation status', async () => {
    await render();

    expect(names()).toEqual(['Ada Admin', 'John Roe', 'Mia Unconfirmed']);
    expect(rows()[0].querySelector('.role-badge')?.textContent).toBe('Administrator');
    expect(rows()[1].querySelector('.status-badge')?.textContent).toBe('Confirmed');
    expect(rows()[2].querySelector('.status-badge')?.textContent).toBe('Awaiting confirmation');
  });

  it('marks the signed-in administrator and does not let them delete themselves', async () => {
    await render();

    expect(rows()[0].textContent).toContain('(you)');
    expect(button('Delete Ada Admin').disabled).toBe(true);
    expect(button('Delete John Roe').disabled).toBe(false);
  });

  it('filters by name or email', async () => {
    await render();

    type('input[type="search"]', 'MIA@');
    await fixture.whenStable();

    expect(names()).toEqual(['Mia Unconfirmed']);
    expect(element.textContent).toContain('1 of 3 users');
  });

  it('offers to clear a search without results', async () => {
    await render();
    type('input[type="search"]', 'nobody');
    await fixture.whenStable();
    expect(element.textContent).toContain('No users match your search');

    await click(button('Clear search'));

    expect(names().length).toBe(3);
  });

  it('shows an error with a retry when the list cannot be loaded', async () => {
    api.list.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 0 })));
    await create();
    expect(element.querySelector('[role="alert"]')?.textContent).toContain(
      "We couldn't load the users",
    );

    api.list.mockReturnValue(of([admin]));
    await click(button('Try again'));

    expect(names()).toEqual(['Ada Admin']);
  });

  it('creates a user and says a confirmation email was sent', async () => {
    await render();
    const created = buildUser({
      id: 'new',
      fullName: 'Bea New',
      email: 'bea@example.com',
      isEmailConfirmed: false,
    });
    api.create.mockReturnValue(of(created));

    await click(button('New user'));
    type('#user-name', 'Bea New');
    type('#user-email', 'bea@example.com');
    type('#user-password', 'Secret123');
    await submitForm();

    expect(api.create).toHaveBeenCalledWith({
      fullName: 'Bea New',
      email: 'bea@example.com',
      role: 'User',
      password: 'Secret123',
    });
    expect(names()).toEqual(['Ada Admin', 'Bea New', 'John Roe', 'Mia Unconfirmed']);
    expect(toasts.success).toHaveBeenCalledWith(
      'User created. A confirmation email was sent to bea@example.com.',
    );
    expect(element.querySelector('dialog')).toBeNull();
  });

  it('keeps the form open and shows the reason when the email is already used', async () => {
    await render();
    api.create.mockReturnValue(
      throwError(
        () =>
          new HttpErrorResponse({
            status: 409,
            error: { title: 'Another account already uses this email.' },
          }),
      ),
    );

    await click(button('New user'));
    type('#user-name', 'Bea New');
    type('#user-email', 'john@example.com');
    type('#user-password', 'Secret123');
    await submitForm();

    expect(element.querySelector('dialog .alert')?.textContent).toContain(
      'already uses this email',
    );
    expect(names().length).toBe(3);
  });

  it('edits a user', async () => {
    await render();
    api.update.mockReturnValue(of({ ...john, fullName: 'John Smith', role: 'Admin' }));

    await click(button('Edit John Roe'));
    expect(element.querySelector<HTMLInputElement>('#user-name')!.value).toBe('John Roe');
    type('#user-name', 'John Smith');
    await submitForm();

    expect(api.update).toHaveBeenCalledWith('john', {
      fullName: 'John Smith',
      email: 'john@example.com',
      role: 'User',
      password: null,
    });
    expect(names()).toContain('John Smith');
    expect(toasts.success).toHaveBeenCalledWith('User updated.');
  });

  it('says so when a changed email needs to be confirmed again', async () => {
    await render();
    api.update.mockReturnValue(
      of({ ...john, email: 'john.new@example.com', isEmailConfirmed: false }),
    );

    await click(button('Edit John Roe'));
    type('#user-email', 'john.new@example.com');
    await submitForm();

    expect(toasts.success).toHaveBeenCalledWith(
      'User updated. A confirmation email was sent to john.new@example.com.',
    );
    expect(rows()[1].querySelector('.status-badge')?.textContent).toBe('Awaiting confirmation');
  });

  it('does not claim an email was sent when an unconfirmed user is edited without changing their address', async () => {
    await render();
    api.update.mockReturnValue(of({ ...mia, fullName: 'Mia Renamed' }));

    await click(button('Edit Mia Unconfirmed'));
    type('#user-name', 'Mia Renamed');
    await submitForm();

    expect(toasts.success).toHaveBeenCalledWith('User updated.');
  });

  it('keeps the navigation bar in sync when administrators edit themselves', async () => {
    await render();
    const renamed = { ...admin, fullName: 'Ada Renamed' };
    api.update.mockReturnValue(of(renamed));

    await click(button('Edit Ada Admin'));
    type('#user-name', 'Ada Renamed');
    await submitForm();

    expect(auth.updateUser).toHaveBeenCalledWith(renamed);
  });

  it('uploads a photo for the user being edited and shows it straight away', async () => {
    await render();
    const photo = new File([new Uint8Array(8)], 'john.png', { type: 'image/png' });
    api.uploadPhoto.mockReturnValue(of({ ...john, photoVersion: 'v1' }));
    await click(button('Edit John Roe'));

    const picker = element.querySelector<HTMLInputElement>('dialog input[type="file"]')!;
    Object.defineProperty(picker, 'files', { value: [photo], configurable: true });
    picker.dispatchEvent(new Event('change'));
    await fixture.whenStable();

    expect(api.uploadPhoto).toHaveBeenCalledWith('john', photo);
    expect(toasts.success).toHaveBeenCalledWith('Photo updated.');
    expect(element.querySelector('dialog app-photo-editor img')).not.toBeNull();
    expect(rows()[1].querySelector('img')).not.toBeNull();
  });

  it('reports why a photo was rejected by the API', async () => {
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
    await click(button('Edit John Roe'));

    const picker = element.querySelector<HTMLInputElement>('dialog input[type="file"]')!;
    Object.defineProperty(picker, 'files', {
      value: [new File([new Uint8Array(8)], 'fake.png', { type: 'image/png' })],
      configurable: true,
    });
    picker.dispatchEvent(new Event('change'));
    await fixture.whenStable();

    expect(toasts.error).toHaveBeenCalledWith('The photo must be a JPEG, PNG or WebP image.');
  });

  it('deletes a user only after confirmation', async () => {
    await render();
    api.delete.mockReturnValue(of(undefined));

    await click(button('Delete John Roe'));
    expect(element.querySelector('dialog')?.textContent).toContain('John Roe (john@example.com)');
    expect(api.delete).not.toHaveBeenCalled();

    await click(button('Delete', element.querySelector('dialog')!));

    expect(api.delete).toHaveBeenCalledWith('john');
    expect(names()).toEqual(['Ada Admin', 'Mia Unconfirmed']);
    expect(toasts.success).toHaveBeenCalledWith('User deleted.');
  });

  it('keeps the user when the deletion is cancelled', async () => {
    await render();

    await click(button('Delete John Roe'));
    await click(button('Cancel', element.querySelector('dialog')!));

    expect(api.delete).not.toHaveBeenCalled();
    expect(element.querySelector('dialog')).toBeNull();
    expect(names().length).toBe(3);
  });

  it('reports a failed deletion and keeps the user in the list', async () => {
    await render();
    api.delete.mockReturnValue(
      throwError(
        () =>
          new HttpErrorResponse({ status: 404, error: { title: 'The user no longer exists.' } }),
      ),
    );

    await click(button('Delete John Roe'));
    await click(button('Delete', element.querySelector('dialog')!));

    expect(toasts.error).toHaveBeenCalledWith('The user no longer exists.');
    expect(names().length).toBe(3);
  });
});
