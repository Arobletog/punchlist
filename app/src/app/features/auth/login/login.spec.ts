import { HttpErrorResponse } from '@angular/common/http';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { AuthService } from '../../../core/auth/auth-service';
import { RememberedUser } from '../../../core/models/auth.models';
import { environment } from '../../../../environments/environment';
import { buildSession } from '../../../../testing/fixtures';
import { Login } from './login';

describe('Login', () => {
  const rememberedUser = signal<RememberedUser | null>(null);
  const auth = {
    login: vi.fn(),
    resendConfirmation: vi.fn(),
    forgetUser: vi.fn(() => rememberedUser.set(null)),
    rememberedUser,
  };
  let fixture: ComponentFixture<Login>;
  let element: HTMLElement;
  let navigateByUrl: ReturnType<typeof vi.spyOn>;

  beforeEach(() => {
    vi.clearAllMocks();
    rememberedUser.set(null);
  });

  async function render(): Promise<void> {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: AuthService, useValue: auth }],
    });

    fixture = TestBed.createComponent(Login);
    element = fixture.nativeElement;
    document.body.appendChild(element);
    navigateByUrl = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    await fixture.whenStable();
  }

  afterEach(() => element?.remove());

  function type(selector: string, value: string): void {
    const input = element.querySelector<HTMLInputElement>(selector)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
  }

  /** What pressing Enter, or the step's button, does. */
  async function submit(): Promise<void> {
    element.querySelector('form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
  }

  async function enterEmail(email: string): Promise<void> {
    type('#email', email);
    await submit();
  }

  async function signIn(email: string, password: string): Promise<void> {
    await enterEmail(email);
    type('#password', password);
    await submit();
  }

  function button(label: string): HTMLButtonElement {
    return Array.from(element.querySelectorAll('button')).find((candidate) =>
      candidate.textContent!.includes(label),
    )!;
  }

  function feedback(): string[] {
    return Array.from(element.querySelectorAll('.invalid-feedback')).map((node) =>
      node.textContent!.trim(),
    );
  }

  describe('first step: the email', () => {
    it('asks for the email only', async () => {
      await render();

      expect(element.querySelector('#email')).not.toBeNull();
      expect(element.querySelector('#password')).toBeNull();
      expect(button('Next')).toBeDefined();
    });

    it('moves on to the password without asking the server anything', async () => {
      await render();

      await enterEmail('jane@example.com');

      expect(auth.login).not.toHaveBeenCalled();
      expect(element.querySelector('#email')).toBeNull();
      expect(element.querySelector('#password')).not.toBeNull();
      expect(element.querySelector('h1')?.textContent).toBe('Enter your password');
    });

    it('puts the cursor in the password field', async () => {
      await render();

      await enterEmail('jane@example.com');

      expect(document.activeElement?.id).toBe('password');
    });

    it('does not move on without a valid email', async () => {
      await render();

      await enterEmail('not-an-email');

      expect(feedback()).toEqual(['Enter a valid email address.']);
      expect(element.querySelector('#password')).toBeNull();
    });

    it('requires an email', async () => {
      await render();

      await submit();

      expect(feedback()).toEqual(['Email is required.']);
    });
  });

  describe('second step: the password', () => {
    it('shows which account is signing in, with a way back', async () => {
      await render();
      await enterEmail('jane@example.com');
      expect(element.querySelector('.identity-chip__email')?.textContent).toBe('jane@example.com');

      button('Change').click();
      await fixture.whenStable();

      expect(element.querySelector('#password')).toBeNull();
      expect(element.querySelector<HTMLInputElement>('#email')!.value).toBe('');
      expect(document.activeElement?.id).toBe('email');
    });

    it('offers a way out for someone who forgot their password, under the password field', async () => {
      await render();
      await enterEmail('jane@example.com');

      const link = element
        .querySelector('#password')!
        .closest('.mb-4')!
        .querySelector('.field-foot a');

      expect(link?.textContent).toBe('Forgot password?');
      expect(link?.getAttribute('href')).toBe('/forgot-password');
    });

    it('tells password managers which account the password belongs to', async () => {
      await render();
      await enterEmail('jane@example.com');

      const username = element.querySelector<HTMLInputElement>('input[autocomplete="username"]')!;

      expect(username.value).toBe('jane@example.com');
      expect(element.querySelector('#password')?.getAttribute('autocomplete')).toBe(
        'current-password',
      );
    });

    it('requires a password', async () => {
      await render();
      await enterEmail('jane@example.com');

      await submit();

      expect(auth.login).not.toHaveBeenCalled();
      expect(feedback()).toEqual(['Password is required.']);
    });

    it('can show and hide the password', async () => {
      await render();
      await enterEmail('jane@example.com');
      const password = element.querySelector<HTMLInputElement>('#password')!;
      const toggle = element.querySelector<HTMLButtonElement>('.input-icon__action')!;
      expect(password.type).toBe('password');
      expect(toggle.getAttribute('aria-label')).toBe('Show password');

      toggle.click();
      await fixture.whenStable();
      expect(password.type).toBe('text');
      expect(toggle.getAttribute('aria-label')).toBe('Hide password');

      toggle.click();
      await fixture.whenStable();
      expect(password.type).toBe('password');
      expect(auth.login).not.toHaveBeenCalled();
    });
  });

  it('signs in and goes to the tasks page', async () => {
    await render();
    auth.login.mockReturnValue(of(buildSession()));

    await signIn('jane@example.com', 'Secret123');

    expect(auth.login).toHaveBeenCalledWith({ email: 'jane@example.com', password: 'Secret123' });
    expect(navigateByUrl).toHaveBeenCalledWith('/tasks');
  });

  it('returns to the page the user originally asked for', async () => {
    await render();
    auth.login.mockReturnValue(of(buildSession()));
    fixture.componentRef.setInput('returnUrl', '/tasks?filter=done');

    await signIn('jane@example.com', 'Secret123');

    expect(navigateByUrl).toHaveBeenCalledWith('/tasks?filter=done');
  });

  it('ignores a return URL that points to another site', async () => {
    await render();
    auth.login.mockReturnValue(of(buildSession()));
    fixture.componentRef.setInput('returnUrl', '//evil.example.com');

    await signIn('jane@example.com', 'Secret123');

    expect(navigateByUrl).toHaveBeenCalledWith('/tasks');
  });

  it('shows the API message when the credentials are wrong, and stays on the password step', async () => {
    await render();
    auth.login.mockReturnValue(
      throwError(
        () =>
          new HttpErrorResponse({ status: 401, error: { title: 'Invalid email or password.' } }),
      ),
    );

    await signIn('jane@example.com', 'Wrong123');

    expect(element.querySelector('.alert')?.textContent).toContain('Invalid email or password.');
    expect(navigateByUrl).not.toHaveBeenCalled();
    expect(element.querySelector('#password')).not.toBeNull();
    expect(element.querySelector<HTMLButtonElement>('button[type="submit"]')!.disabled).toBe(false);
  });

  it('signs in with the demo account in one click, from the first step', async () => {
    await render();
    auth.login.mockReturnValue(of(buildSession()));

    element.querySelector<HTMLButtonElement>('.demo-hint button')!.click();
    await fixture.whenStable();

    expect(auth.login).toHaveBeenCalledWith({
      email: 'demo@taskmanager.dev',
      password: 'Demo123!',
    });
  });

  describe('when the email is not confirmed yet', () => {
    async function loginWithUnconfirmedAccount(): Promise<void> {
      await render();
      auth.login.mockReturnValue(
        throwError(
          () =>
            new HttpErrorResponse({
              status: 403,
              error: {
                title: 'Confirm your email address before signing in.',
                code: 'auth.email_not_confirmed',
              },
            }),
        ),
      );
      await signIn('jane@example.com', 'Secret123');
    }

    it('explains what to do instead of showing a plain error', async () => {
      await loginWithUnconfirmedAccount();

      expect(element.querySelector('.alert-warning')?.textContent).toContain(
        'Confirm your email first',
      );
      expect(element.querySelector('.alert-warning')?.textContent).toContain('jane@example.com');
      expect(element.querySelector('.alert-danger')).toBeNull();
      expect(navigateByUrl).not.toHaveBeenCalled();
    });

    it('can send the confirmation email again', async () => {
      await loginWithUnconfirmedAccount();
      auth.resendConfirmation.mockReturnValue(of(undefined));

      button('Send the email again').click();
      await fixture.whenStable();

      expect(auth.resendConfirmation).toHaveBeenCalledWith('jane@example.com');
      expect(element.querySelector('.alert-warning')?.textContent).toContain(
        'A new link is on its way.',
      );
    });
  });

  describe('with a remembered user', () => {
    const jane: RememberedUser = {
      id: 'user-1',
      email: 'jane@example.com',
      fullName: 'Jane Doe',
      photoVersion: 'v7',
    };

    it('greets them by name and shows their photo', async () => {
      rememberedUser.set(jane);
      await render();

      expect(element.querySelector('h1')?.textContent).toContain('Welcome back, Jane');
      expect(element.querySelector('.welcome-back')?.textContent).toContain('jane@example.com');
      expect(element.querySelector<HTMLImageElement>('.welcome-back img')?.src).toBe(
        `${environment.apiUrl}/users/user-1/photo?v=v7`,
      );
    });

    it('shows their initials when they have no photo', async () => {
      rememberedUser.set({ ...jane, photoVersion: null });
      await render();

      expect(element.querySelector('.welcome-back img')).toBeNull();
      expect(element.querySelector('.welcome-back .avatar')?.textContent?.trim()).toBe('JD');
    });

    it('skips the first step and only asks for the password', async () => {
      rememberedUser.set(jane);
      await render();
      auth.login.mockReturnValue(of(buildSession()));
      expect(element.querySelector('#email')).toBeNull();
      expect(element.querySelector('.identity-chip')).toBeNull();

      type('#password', 'Secret123');
      await submit();

      expect(auth.login).toHaveBeenCalledWith({ email: 'jane@example.com', password: 'Secret123' });
    });

    it('lets someone else sign in instead, starting from the first step', async () => {
      rememberedUser.set(jane);
      await render();

      button('Not you?').click();
      await fixture.whenStable();

      expect(auth.forgetUser).toHaveBeenCalled();
      expect(element.querySelector('.welcome-back')).toBeNull();
      expect(element.querySelector<HTMLInputElement>('#email')!.value).toBe('');
      expect(element.querySelector('#password')).toBeNull();
    });
  });
});
