import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { AuthService } from '../../../core/auth/auth-service';
import { buildUser } from '../../../../testing/fixtures';
import { Register } from './register';

describe('Register', () => {
  const auth = { register: vi.fn(), resendConfirmation: vi.fn() };
  let fixture: ComponentFixture<Register>;
  let element: HTMLElement;

  beforeEach(async () => {
    vi.resetAllMocks();
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: AuthService, useValue: auth }],
    });

    fixture = TestBed.createComponent(Register);
    element = fixture.nativeElement;
    await fixture.whenStable();
  });

  function type(selector: string, value: string): void {
    const input = element.querySelector<HTMLInputElement>(selector)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
  }

  async function fillAndSubmit(password = 'Secret123'): Promise<void> {
    type('#fullName', 'Jane Doe');
    type('#email', 'jane@example.com');
    type('#password', password);
    element.querySelector('form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
  }

  it('does not call the API when the password is too weak', async () => {
    await fillAndSubmit('weakpassword');

    expect(auth.register).not.toHaveBeenCalled();
    expect(element.querySelector('.invalid-feedback')?.textContent).toContain('uppercase letter');
  });

  it('asks the user to check their inbox after registering, instead of signing them in', async () => {
    auth.register.mockReturnValue(of(buildUser({ isEmailConfirmed: false })));

    await fillAndSubmit();

    expect(auth.register).toHaveBeenCalledWith({
      fullName: 'Jane Doe',
      email: 'jane@example.com',
      password: 'Secret123',
    });
    expect(element.querySelector('h1')?.textContent).toBe('Check your inbox');
    expect(element.textContent).toContain('jane@example.com');
    expect(element.querySelector('form')).toBeNull();
    expect(element.querySelector('a.btn')?.getAttribute('href')).toBe('/login');
  });

  it('can send the confirmation email again', async () => {
    auth.register.mockReturnValue(of(buildUser({ isEmailConfirmed: false })));
    auth.resendConfirmation.mockReturnValue(of(undefined));
    await fillAndSubmit();

    element.querySelector<HTMLButtonElement>('button.btn-link')!.click();
    await fixture.whenStable();

    expect(auth.resendConfirmation).toHaveBeenCalledWith('jane@example.com');
    expect(element.textContent).toContain('A new link is on its way.');
  });

  it('shows the API message when the email is already registered', async () => {
    auth.register.mockReturnValue(
      throwError(
        () =>
          new HttpErrorResponse({
            status: 409,
            error: { title: 'An account with this email already exists.' },
          }),
      ),
    );

    await fillAndSubmit();

    expect(element.querySelector('.alert')?.textContent).toContain('already exists');
    expect(element.querySelector('h1')?.textContent).toBe('Create your account');
    expect(element.querySelector<HTMLButtonElement>('button[type="submit"]')!.disabled).toBe(false);
  });

  it('shows validation errors from the API under the matching field', async () => {
    auth.register.mockReturnValue(
      throwError(
        () =>
          new HttpErrorResponse({
            status: 400,
            error: {
              title: 'One or more validation errors occurred.',
              errors: { Email: ['Email is not valid.'] },
            },
          }),
      ),
    );

    await fillAndSubmit();

    expect(element.querySelector('#email + .invalid-feedback')?.textContent).toBe(
      'Email is not valid.',
    );
  });
});
