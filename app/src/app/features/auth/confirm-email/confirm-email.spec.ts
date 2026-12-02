import { HttpErrorResponse } from '@angular/common/http';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Subject, of, throwError } from 'rxjs';
import { AuthService } from '../../../core/auth/auth-service';
import { ConfirmEmail } from './confirm-email';

describe('ConfirmEmail', () => {
  const isAuthenticated = signal(false);
  const auth = { confirmEmail: vi.fn(), resendConfirmation: vi.fn(), isAuthenticated };
  let fixture: ComponentFixture<ConfirmEmail>;
  let element: HTMLElement;

  beforeEach(() => {
    vi.resetAllMocks();
    isAuthenticated.set(false);
  });

  /** Renders the page as the router would for `/confirm-email?userId=…&token=…`. */
  async function open(query: { userId?: string; token?: string }): Promise<void> {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: AuthService, useValue: auth }],
    });

    fixture = TestBed.createComponent(ConfirmEmail);
    fixture.componentRef.setInput('userId', query.userId);
    fixture.componentRef.setInput('token', query.token);
    element = fixture.nativeElement;
    await fixture.whenStable();
  }

  function invalidLink(): HttpErrorResponse {
    return new HttpErrorResponse({
      status: 400,
      error: {
        title: 'One or more validation errors occurred.',
        errors: { Token: ['This confirmation link is invalid or has expired. Request a new one.'] },
      },
    });
  }

  it('confirms the email with the values from the link as soon as it opens', async () => {
    auth.confirmEmail.mockReturnValue(of(undefined));

    await open({ userId: 'user-1', token: 'token-123' });

    expect(auth.confirmEmail).toHaveBeenCalledWith('user-1', 'token-123');
    expect(element.querySelector('h1')?.textContent).toBe('Email confirmed');
    expect(element.querySelector('a.btn')?.getAttribute('href')).toBe('/login');
  });

  it('shows progress while the confirmation is in flight', async () => {
    auth.confirmEmail.mockReturnValue(new Subject<void>());

    await open({ userId: 'user-1', token: 'token-123' });

    expect(element.querySelector('[role="status"]')?.textContent).toContain(
      'Confirming your email',
    );
  });

  it('sends a signed-in user back to the app rather than to the login page', async () => {
    isAuthenticated.set(true);
    auth.confirmEmail.mockReturnValue(of(undefined));

    await open({ userId: 'user-1', token: 'token-123' });

    expect(element.querySelector('a.btn')?.getAttribute('href')).toBe('/tasks');
  });

  it('explains an invalid or expired link with the reason given by the API', async () => {
    auth.confirmEmail.mockReturnValue(throwError(invalidLink));

    await open({ userId: 'user-1', token: 'expired' });

    expect(element.querySelector('h1')?.textContent).toBe("We couldn't confirm your email");
    expect(element.querySelector('[role="alert"]')?.textContent).toContain(
      'invalid or has expired',
    );
  });

  it('does not call the API for a link without its parameters', async () => {
    await open({ userId: 'user-1' });

    expect(auth.confirmEmail).not.toHaveBeenCalled();
    expect(element.querySelector('[role="alert"]')?.textContent).toContain('incomplete');
  });

  it('offers to send a new link after a failure', async () => {
    auth.confirmEmail.mockReturnValue(throwError(invalidLink));
    auth.resendConfirmation.mockReturnValue(of(undefined));
    await open({ userId: 'user-1', token: 'expired' });

    const input = element.querySelector<HTMLInputElement>('#resend-email')!;
    input.value = 'jane@example.com';
    input.dispatchEvent(new Event('input'));
    element.querySelector('form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();

    expect(auth.resendConfirmation).toHaveBeenCalledWith('jane@example.com');
    expect(element.querySelector('.alert-success')?.textContent).toContain(
      'a new link is on its way',
    );
  });

  it('does not ask for a new link without a valid email', async () => {
    auth.confirmEmail.mockReturnValue(throwError(invalidLink));
    await open({ userId: 'user-1', token: 'expired' });

    element.querySelector('form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();

    expect(auth.resendConfirmation).not.toHaveBeenCalled();
    expect(element.querySelector('.invalid-feedback')?.textContent).toBe('Email is required.');
  });
});
