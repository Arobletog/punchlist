import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { AuthService } from '../../../core/auth/auth-service';
import { ResetPassword } from './reset-password';

describe('ResetPassword', () => {
  const auth = { resetPassword: vi.fn() };
  let fixture: ComponentFixture<ResetPassword>;
  let element: HTMLElement;

  beforeEach(() => vi.resetAllMocks());

  /** Renders the page as the router would for `/reset-password?userId=…&token=…`. */
  async function open(
    query: { userId?: string; token?: string } = { userId: 'user-1', token: 'token-123' },
  ): Promise<void> {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: AuthService, useValue: auth }],
    });
    fixture = TestBed.createComponent(ResetPassword);
    fixture.componentRef.setInput('userId', query.userId);
    fixture.componentRef.setInput('token', query.token);
    element = fixture.nativeElement;
    await fixture.whenStable();
  }

  function type(selector: string, value: string): void {
    const input = element.querySelector<HTMLInputElement>(selector)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
  }

  async function submit(password: string, repeat = password): Promise<void> {
    type('#new-password', password);
    type('#confirm-password', repeat);
    element.querySelector('form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
  }

  function errors(): string[] {
    return Array.from(element.querySelectorAll('.invalid-feedback')).map((node) =>
      node.textContent!.trim(),
    );
  }

  it('sets the new password with the values from the link', async () => {
    auth.resetPassword.mockReturnValue(of(undefined));
    await open();

    await submit('NewSecret9');

    expect(auth.resetPassword).toHaveBeenCalledWith('user-1', 'token-123', 'NewSecret9');
    expect(element.querySelector('h1')?.textContent).toBe('Password changed');
    expect(element.querySelector('a.btn')?.getAttribute('href')).toBe('/login');
  });

  it('does not call the API when the two passwords differ', async () => {
    await open();

    await submit('NewSecret9', 'NewSecret8');

    expect(auth.resetPassword).not.toHaveBeenCalled();
    expect(errors()).toEqual(['The two passwords do not match.']);
  });

  it('clears the mismatch as soon as the two passwords agree', async () => {
    auth.resetPassword.mockReturnValue(of(undefined));
    await open();
    await submit('NewSecret9', 'NewSecret8');

    await submit('NewSecret9', 'NewSecret9');

    expect(auth.resetPassword).toHaveBeenCalled();
  });

  it('applies the password policy before calling the API', async () => {
    await open();

    await submit('weakpassword');

    expect(auth.resetPassword).not.toHaveBeenCalled();
    expect(errors()[0]).toContain('uppercase letter');
  });

  it('requires both fields', async () => {
    await open();

    element.querySelector('form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();

    expect(errors()).toEqual(['Password is required.', 'This field is required.']);
  });

  it('keeps the form when the server cannot be reached, because the link may still be good', async () => {
    auth.resetPassword.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 0 })));
    await open();

    await submit('NewSecret9');

    expect(element.querySelector('form')).not.toBeNull();
    expect(element.querySelector('[role="alert"]')?.textContent).toBeTruthy();
    expect(element.textContent).not.toContain("This link can't be used");
  });

  it('explains an expired or used link and offers to request a new one', async () => {
    auth.resetPassword.mockReturnValue(
      throwError(
        () =>
          new HttpErrorResponse({
            status: 400,
            error: {
              title: 'One or more validation errors occurred.',
              errors: {
                Token: ['This password reset link is invalid or has expired. Request a new one.'],
              },
            },
          }),
      ),
    );
    await open();

    await submit('NewSecret9');

    expect(element.querySelector('h1')?.textContent).toBe("This link can't be used");
    expect(element.querySelector('[role="alert"]')?.textContent).toContain(
      'invalid or has expired',
    );
    expect(element.querySelector('a.btn')?.getAttribute('href')).toBe('/forgot-password');
  });

  it('shows a password the API rejects under the field and keeps the form', async () => {
    auth.resetPassword.mockReturnValue(
      throwError(
        () =>
          new HttpErrorResponse({
            status: 400,
            error: {
              title: 'One or more validation errors occurred.',
              errors: { NewPassword: ['Password is too common.'] },
            },
          }),
      ),
    );
    await open();

    await submit('NewSecret9');

    expect(errors()).toContain('Password is too common.');
    expect(element.querySelector('form')).not.toBeNull();
    expect(element.querySelector<HTMLButtonElement>('button[type="submit"]')!.disabled).toBe(false);
  });

  it('does not show a form for a link without its parameters', async () => {
    await open({ userId: 'user-1' });

    expect(element.querySelector('form')).toBeNull();
    expect(element.querySelector('[role="alert"]')?.textContent).toContain('incomplete');
  });

  it('can show both passwords while typing', async () => {
    await open();

    element.querySelector<HTMLButtonElement>('.input-icon__action')!.click();
    await fixture.whenStable();

    expect(element.querySelector<HTMLInputElement>('#new-password')!.type).toBe('text');
    expect(element.querySelector<HTMLInputElement>('#confirm-password')!.type).toBe('text');
  });
});
