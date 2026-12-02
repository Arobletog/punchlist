import { ComponentFixture, TestBed } from '@angular/core/testing';
import { UpdateUserRequest, User } from '../../../core/models/auth.models';
import { buildUser, polyfillDialog } from '../../../../testing/fixtures';
import { UserFormDialog } from './user-form-dialog';

describe('UserFormDialog', () => {
  let fixture: ComponentFixture<UserFormDialog>;
  let element: HTMLElement;
  let saved: UpdateUserRequest[];

  beforeAll(polyfillDialog);

  async function render(user: User | null = null, isSelf = false): Promise<void> {
    fixture = TestBed.createComponent(UserFormDialog);
    element = fixture.nativeElement;
    fixture.componentRef.setInput('user', user);
    fixture.componentRef.setInput('isSelf', isSelf);

    saved = [];
    fixture.componentInstance.saved.subscribe((request) => saved.push(request));

    await fixture.whenStable();
  }

  function type(selector: string, value: string): void {
    const input = element.querySelector<HTMLInputElement | HTMLSelectElement>(selector)!;
    input.value = value;
    input.dispatchEvent(new Event(input instanceof HTMLSelectElement ? 'change' : 'input'));
  }

  async function submit(): Promise<void> {
    element.querySelector('form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
  }

  function errors(): string[] {
    return Array.from(element.querySelectorAll('.invalid-feedback')).map((node) =>
      node.textContent!.trim(),
    );
  }

  describe('creating a user', () => {
    it('starts empty, as a regular user, without a photo editor', async () => {
      await render();

      expect(element.querySelector('h2')?.textContent).toBe('New user');
      expect(element.querySelector<HTMLInputElement>('#user-name')!.value).toBe('');
      expect(element.querySelector<HTMLSelectElement>('#user-role')!.value).toBe('User');
      expect(element.querySelector('app-photo-editor')).toBeNull();
    });

    it('requires name, email and password', async () => {
      await render();

      await submit();

      expect(saved).toEqual([]);
      expect(errors()).toEqual([
        'Full name is required.',
        'Email is required.',
        'Password is required.',
      ]);
    });

    it('applies the password policy', async () => {
      await render();
      type('#user-name', 'John Roe');
      type('#user-email', 'john@example.com');
      type('#user-password', 'weakpassword');

      await submit();

      expect(saved).toEqual([]);
      expect(errors()[0]).toContain('uppercase letter');
    });

    it('emits the trimmed values', async () => {
      await render();
      type('#user-name', '  John Roe ');
      type('#user-email', 'john@example.com');
      type('#user-role', 'Admin');
      type('#user-password', 'Secret123');

      await submit();

      expect(saved).toEqual([
        { fullName: 'John Roe', email: 'john@example.com', role: 'Admin', password: 'Secret123' },
      ]);
    });
  });

  describe('editing a user', () => {
    const john = buildUser({
      id: 'user-2',
      fullName: 'John Roe',
      email: 'john@example.com',
      role: 'Admin',
    });

    it('starts with the current values and a photo editor', async () => {
      await render(john);

      expect(element.querySelector('h2')?.textContent).toBe('Edit user');
      expect(element.querySelector<HTMLInputElement>('#user-name')!.value).toBe('John Roe');
      expect(element.querySelector<HTMLInputElement>('#user-email')!.value).toBe(
        'john@example.com',
      );
      expect(element.querySelector<HTMLSelectElement>('#user-role')!.value).toBe('Admin');
      expect(element.querySelector('app-photo-editor')).not.toBeNull();
    });

    it('keeps the current password when none is typed', async () => {
      await render(john);
      type('#user-name', 'John Smith');

      await submit();

      expect(saved).toEqual([
        { fullName: 'John Smith', email: 'john@example.com', role: 'Admin', password: null },
      ]);
    });

    it('still applies the password policy when a new password is typed', async () => {
      await render(john);
      type('#user-password', 'short');

      await submit();

      expect(saved).toEqual([]);
      expect(errors()).toEqual(['Password must be at least 8 characters.']);
    });

    it('does not lose what was typed when the photo changes', async () => {
      await render(john);
      type('#user-name', 'Half typed');

      fixture.componentRef.setInput('user', { ...john, photoVersion: 'v2' });
      await fixture.whenStable();

      expect(element.querySelector<HTMLInputElement>('#user-name')!.value).toBe('Half typed');
    });

    it('locks the role when administrators edit themselves, and still sends it', async () => {
      await render(john, true);

      expect(element.querySelector<HTMLSelectElement>('#user-role')!.disabled).toBe(true);
      expect(element.textContent).toContain('You cannot change your own role.');

      await submit();
      expect(saved[0].role).toBe('Admin');
    });

    it('locks the email when administrators edit themselves, and still sends it', async () => {
      await render(john, true);

      expect(element.querySelector<HTMLInputElement>('#user-email')!.disabled).toBe(true);
      expect(element.querySelector('#user-email-help')!.textContent).toContain(
        'cannot change your own email',
      );
      await submit();

      expect(saved[0].email).toBeTruthy();
    });

    it('passes photo changes on to the page', async () => {
      await render({ ...john, photoVersion: 'v1' });
      const removed = vi.fn();
      fixture.componentInstance.photoRemoved.subscribe(removed);

      const remove = Array.from(element.querySelectorAll('button')).find(
        (button) => button.textContent!.trim() === 'Remove',
      )!;
      remove.click();

      expect(removed).toHaveBeenCalled();
    });
  });

  it('shows a validation error from the API under its field, without a redundant alert above the form', async () => {
    await render();

    fixture.componentRef.setInput('error', {
      message: 'One or more validation errors occurred.',
      fieldErrors: { email: 'Email is not valid.' },
      code: null,
    });
    await fixture.whenStable();

    expect(errors()).toContain('Email is not valid.');
    expect(element.querySelector('.alert')).toBeNull();
  });

  it('shows other API failures above the form', async () => {
    await render();

    fixture.componentRef.setInput('error', {
      message: 'Another account already uses this email.',
      fieldErrors: {},
      code: 'user.email_taken',
    });
    await fixture.whenStable();

    expect(element.querySelector('.alert')?.textContent).toContain('already uses this email');
  });

  it('cannot be closed while saving', async () => {
    await render();
    const cancelled = vi.fn();
    fixture.componentInstance.cancelled.subscribe(cancelled);
    fixture.componentRef.setInput('saving', true);
    await fixture.whenStable();

    element.querySelector('dialog')!.dispatchEvent(new Event('cancel', { cancelable: true }));

    expect(cancelled).not.toHaveBeenCalled();
  });
});
