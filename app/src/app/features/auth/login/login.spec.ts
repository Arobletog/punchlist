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
    navigateByUrl = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    await fixture.whenStable();
  }

  function type(selector: string, value: string): void {
    const input = element.querySelector<HTMLInputElement>(selector)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
  }

  async function submit(): Promise<void> {
    element.querySelector('form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
  }

  function button(label: string): HTMLButtonElement {
    return Array.from(element.querySelectorAll('button')).find((candidate) =>
      candidate.textContent!.includes(label),
    )!;
  }

  it('does not call the API with an invalid form and shows field errors', async () => {
    await render();
    type('#email', 'not-an-email');

    await submit();

    expect(auth.login).not.toHaveBeenCalled();
    const messages = Array.from(element.querySelectorAll('.invalid-feedback')).map((node) => node.textContent);
    expect(messages).toEqual(['Enter a valid email address.', 'Password is required.']);
  });

  it('signs in and goes to the tasks page', async () => {
    await render();
    auth.login.mockReturnValue(of(buildSession()));
    type('#email', 'jane@example.com');
    type('#password', 'Secret123');

    await submit();

    expect(auth.login).toHaveBeenCalledWith({ email: 'jane@example.com', password: 'Secret123' });
    expect(navigateByUrl).toHaveBeenCalledWith('/tasks');
  });

  it('returns to the page the user originally asked for', async () => {
    await render();
    auth.login.mockReturnValue(of(buildSession()));
    fixture.componentRef.setInput('returnUrl', '/tasks?filter=done');
    type('#email', 'jane@example.com');
    type('#password', 'Secret123');

    await submit();

    expect(navigateByUrl).toHaveBeenCalledWith('/tasks?filter=done');
  });

  it('ignores a return URL that points to another site', async () => {
    await render();
    auth.login.mockReturnValue(of(buildSession()));
    fixture.componentRef.setInput('returnUrl', '//evil.example.com');
    type('#email', 'jane@example.com');
    type('#password', 'Secret123');

    await submit();

    expect(navigateByUrl).toHaveBeenCalledWith('/tasks');
  });

  it('shows the API message when the credentials are wrong', async () => {
    await render();
    auth.login.mockReturnValue(
      throwError(() => new HttpErrorResponse({ status: 401, error: { title: 'Invalid email or password.' } })),
    );
    type('#email', 'jane@example.com');
    type('#password', 'Wrong123');

    await submit();

    expect(element.querySelector('.alert')?.textContent).toContain('Invalid email or password.');
    expect(navigateByUrl).not.toHaveBeenCalled();
    expect(element.querySelector<HTMLButtonElement>('button[type="submit"]')!.disabled).toBe(false);
  });

  it('signs in with the demo account in one click', async () => {
    await render();
    auth.login.mockReturnValue(of(buildSession()));

    element.querySelector<HTMLButtonElement>('.demo-hint button')!.click();
    await fixture.whenStable();

    expect(auth.login).toHaveBeenCalledWith({ email: 'demo@taskmanager.dev', password: 'Demo123!' });
  });

  it('can show and hide the password', async () => {
    await render();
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
  });

  it('does not submit the form when the password is revealed', async () => {
    await render();

    element.querySelector<HTMLButtonElement>('.input-icon__action')!.click();
    await fixture.whenStable();

    expect(auth.login).not.toHaveBeenCalled();
    expect(element.querySelector('.invalid-feedback')).toBeNull();
  });

  describe('when the email is not confirmed yet', () => {
    async function loginWithUnconfirmedAccount(): Promise<void> {
      await render();
      auth.login.mockReturnValue(
        throwError(
          () =>
            new HttpErrorResponse({
              status: 403,
              error: { title: 'Confirm your email address before signing in.', code: 'auth.email_not_confirmed' },
            }),
        ),
      );
      type('#email', 'jane@example.com');
      type('#password', 'Secret123');
      await submit();
    }

    it('explains what to do instead of showing a plain error', async () => {
      await loginWithUnconfirmedAccount();

      expect(element.querySelector('.alert-warning')?.textContent).toContain('Confirm your email first');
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
      expect(element.querySelector('.alert-warning')?.textContent).toContain('A new link is on its way.');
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

    it('only asks for the password', async () => {
      rememberedUser.set(jane);
      await render();
      auth.login.mockReturnValue(of(buildSession()));
      expect(element.querySelector('#email')).toBeNull();

      type('#password', 'Secret123');
      await submit();

      expect(auth.login).toHaveBeenCalledWith({ email: 'jane@example.com', password: 'Secret123' });
    });

    it('lets someone else sign in instead', async () => {
      rememberedUser.set(jane);
      await render();

      button('Not you?').click();
      await fixture.whenStable();

      expect(auth.forgetUser).toHaveBeenCalled();
      expect(element.querySelector('.welcome-back')).toBeNull();
      expect(element.querySelector<HTMLInputElement>('#email')!.value).toBe('');
    });
  });
});
