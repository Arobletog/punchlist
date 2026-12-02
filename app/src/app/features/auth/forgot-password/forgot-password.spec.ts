import { HttpErrorResponse } from '@angular/common/http';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { AuthService } from '../../../core/auth/auth-service';
import { RememberedUser } from '../../../core/models/auth.models';
import { ForgotPassword } from './forgot-password';

describe('ForgotPassword', () => {
  const rememberedUser = signal<RememberedUser | null>(null);
  const auth = { forgotPassword: vi.fn(), rememberedUser };
  let fixture: ComponentFixture<ForgotPassword>;
  let element: HTMLElement;

  beforeEach(() => {
    vi.resetAllMocks();
    rememberedUser.set(null);
  });

  async function render(): Promise<void> {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: AuthService, useValue: auth }],
    });
    fixture = TestBed.createComponent(ForgotPassword);
    element = fixture.nativeElement;
    await fixture.whenStable();
  }

  async function submit(email?: string): Promise<void> {
    if (email !== undefined) {
      const input = element.querySelector<HTMLInputElement>('#forgot-email')!;
      input.value = email;
      input.dispatchEvent(new Event('input'));
    }

    element.querySelector('form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
  }

  it('asks for a reset link and tells the user to check their inbox', async () => {
    auth.forgotPassword.mockReturnValue(of(undefined));
    await render();

    await submit('jane@example.com');

    expect(auth.forgotPassword).toHaveBeenCalledWith('jane@example.com');
    expect(element.querySelector('h1')?.textContent).toBe('Check your inbox');
    expect(element.textContent).toContain('jane@example.com');
    expect(element.querySelector('form')).toBeNull();
  });

  it('does not say whether the address has an account', async () => {
    auth.forgotPassword.mockReturnValue(of(undefined));
    await render();

    await submit('nobody@example.com');

    expect(element.textContent).toContain('If nobody@example.com belongs to an account');
  });

  it('does not call the API without a valid email', async () => {
    await render();

    await submit('not-an-email');

    expect(auth.forgotPassword).not.toHaveBeenCalled();
    expect(element.querySelector('.invalid-feedback')?.textContent).toBe(
      'Enter a valid email address.',
    );
  });

  it('starts with the email of whoever signed in here last', async () => {
    rememberedUser.set({
      id: 'user-1',
      email: 'jane@example.com',
      fullName: 'Jane Doe',
      photoVersion: null,
    });

    await render();

    expect(element.querySelector<HTMLInputElement>('#forgot-email')!.value).toBe(
      'jane@example.com',
    );
  });

  it('shows the problem and lets the user try again when the request fails', async () => {
    auth.forgotPassword.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 0 })));
    await render();

    await submit('jane@example.com');

    expect(element.querySelector('.alert')?.textContent).toContain('Cannot reach the server');
    expect(element.querySelector<HTMLButtonElement>('button[type="submit"]')!.disabled).toBe(false);
  });

  it('links back to the login page', async () => {
    await render();

    expect(element.querySelector('p a')?.getAttribute('href')).toBe('/login');
  });
});
