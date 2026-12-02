import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { environment } from '../../../environments/environment';
import {
  REMEMBERED_USER_STORAGE_KEY,
  SESSION_STORAGE_KEY,
  buildSession,
  buildUser,
} from '../../../testing/fixtures';
import { AuthService } from './auth-service';

describe('AuthService', () => {
  let http: HttpTestingController;

  function createService(): AuthService {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);

    return TestBed.inject(AuthService);
  }

  function signIn(service: AuthService, session = buildSession()): void {
    service.login({ email: session.user.email, password: 'Secret123' }).subscribe();
    http.expectOne(`${environment.apiUrl}/auth/login`).flush(session);
  }

  beforeEach(() => localStorage.clear());

  afterEach(() => http.verify());

  it('starts signed out when nothing is stored', () => {
    const service = createService();

    expect(service.isAuthenticated()).toBe(false);
    expect(service.user()).toBeNull();
    expect(service.token()).toBeNull();
    expect(service.rememberedUser()).toBeNull();
  });

  it('stores the session after a successful login', () => {
    const service = createService();
    const session = buildSession();

    service.login({ email: 'jane@example.com', password: 'Secret123' }).subscribe();
    const request = http.expectOne(`${environment.apiUrl}/auth/login`);
    request.flush(session);

    expect(request.request.method).toBe('POST');
    expect(service.isAuthenticated()).toBe(true);
    expect(service.user()?.fullName).toBe('Jane Doe');
    expect(service.token()).toBe('jwt-token');
    expect(JSON.parse(localStorage.getItem(SESSION_STORAGE_KEY)!)).toEqual(session);
  });

  it('does not sign the user in after registering: the email must be confirmed first', () => {
    const service = createService();
    let registered: string | undefined;

    service
      .register({ email: 'jane@example.com', fullName: 'Jane Doe', password: 'Secret123' })
      .subscribe((user) => (registered = user.email));
    http
      .expectOne(`${environment.apiUrl}/auth/register`)
      .flush(buildUser({ isEmailConfirmed: false }));

    expect(registered).toBe('jane@example.com');
    expect(service.isAuthenticated()).toBe(false);
    expect(localStorage.getItem(SESSION_STORAGE_KEY)).toBeNull();
  });

  it('confirms an email with the user id and token from the link', () => {
    const service = createService();

    service.confirmEmail('user-1', 'token-123').subscribe();
    const request = http.expectOne(`${environment.apiUrl}/auth/confirm-email`);
    request.flush(null);

    expect(request.request.body).toEqual({ userId: 'user-1', token: 'token-123' });
  });

  it('asks for a new confirmation email', () => {
    const service = createService();

    service.resendConfirmation('jane@example.com').subscribe();
    const request = http.expectOne(`${environment.apiUrl}/auth/resend-confirmation`);
    request.flush(null);

    expect(request.request.body).toEqual({ email: 'jane@example.com' });
  });

  it('asks for a password reset link', () => {
    const service = createService();

    service.forgotPassword('jane@example.com').subscribe();
    const request = http.expectOne(`${environment.apiUrl}/auth/forgot-password`);
    request.flush(null);

    expect(request.request.body).toEqual({ email: 'jane@example.com' });
  });

  it('sets a new password with the user id and token from the link', () => {
    const service = createService();

    service.resetPassword('user-1', 'token-123', 'NewSecret9').subscribe();
    const request = http.expectOne(`${environment.apiUrl}/auth/reset-password`);
    request.flush(null);

    expect(request.request.body).toEqual({
      userId: 'user-1',
      token: 'token-123',
      newPassword: 'NewSecret9',
    });
    expect(service.isAuthenticated()).toBe(false);
  });

  it('stays signed out when login fails', () => {
    const service = createService();

    service
      .login({ email: 'jane@example.com', password: 'wrong' })
      .subscribe({ error: () => undefined });
    http
      .expectOne(`${environment.apiUrl}/auth/login`)
      .flush({ title: 'Invalid email or password.' }, { status: 401, statusText: 'Unauthorized' });

    expect(service.isAuthenticated()).toBe(false);
    expect(localStorage.getItem(SESSION_STORAGE_KEY)).toBeNull();
    expect(service.rememberedUser()).toBeNull();
  });

  it('restores a valid session from storage', () => {
    localStorage.setItem(SESSION_STORAGE_KEY, JSON.stringify(buildSession()));

    const service = createService();

    expect(service.isAuthenticated()).toBe(true);
    expect(service.token()).toBe('jwt-token');
  });

  it('ignores an expired or corrupted stored session', () => {
    localStorage.setItem(
      SESSION_STORAGE_KEY,
      JSON.stringify(buildSession({ expiresAtUtc: '2020-01-01T00:00:00Z' })),
    );
    expect(createService().isAuthenticated()).toBe(false);

    TestBed.resetTestingModule();
    localStorage.setItem(SESSION_STORAGE_KEY, '{not json');
    expect(createService().isAuthenticated()).toBe(false);
  });

  it('signs out when the token expires during the session', () => {
    vi.useFakeTimers();
    try {
      localStorage.setItem(SESSION_STORAGE_KEY, JSON.stringify(buildSession()));
      const service = createService();

      vi.advanceTimersByTime(2 * 60 * 60 * 1000);

      expect(service.token()).toBeNull();
      expect(service.isAuthenticated()).toBe(false);
    } finally {
      vi.useRealTimers();
    }
  });

  it('clears the session on logout', () => {
    localStorage.setItem(SESSION_STORAGE_KEY, JSON.stringify(buildSession()));
    const service = createService();

    service.logout();

    expect(service.isAuthenticated()).toBe(false);
    expect(localStorage.getItem(SESSION_STORAGE_KEY)).toBeNull();
  });

  describe('isAdmin', () => {
    it('is true only for administrators', () => {
      const service = createService();
      expect(service.isAdmin()).toBe(false);

      signIn(service, buildSession({ user: buildUser({ role: 'Admin' }) }));
      expect(service.isAdmin()).toBe(true);

      signIn(service, buildSession({ user: buildUser({ role: 'User' }) }));
      expect(service.isAdmin()).toBe(false);
    });
  });

  describe('remembered user', () => {
    it('keeps the name, email and photo of whoever signed in, even after they sign out', () => {
      const service = createService();
      signIn(service, buildSession({ user: buildUser({ photoVersion: 'v1' }) }));

      service.logout();

      const expected = {
        id: 'user-1',
        email: 'jane@example.com',
        fullName: 'Jane Doe',
        photoVersion: 'v1',
      };
      expect(service.rememberedUser()).toEqual(expected);
      expect(JSON.parse(localStorage.getItem(REMEMBERED_USER_STORAGE_KEY)!)).toEqual(expected);
    });

    it('never keeps the access token', () => {
      const service = createService();
      signIn(service);

      expect(localStorage.getItem(REMEMBERED_USER_STORAGE_KEY)).not.toContain('jwt-token');
    });

    it('is restored on the next visit', () => {
      const remembered = {
        id: 'user-1',
        email: 'jane@example.com',
        fullName: 'Jane Doe',
        photoVersion: null,
      };
      localStorage.setItem(REMEMBERED_USER_STORAGE_KEY, JSON.stringify(remembered));

      expect(createService().rememberedUser()).toEqual(remembered);
    });

    it('is forgotten on request', () => {
      const service = createService();
      signIn(service);

      service.forgetUser();

      expect(service.rememberedUser()).toBeNull();
      expect(localStorage.getItem(REMEMBERED_USER_STORAGE_KEY)).toBeNull();
    });
  });

  describe('updateUser', () => {
    it('replaces the signed-in user everywhere it is kept', () => {
      const service = createService();
      signIn(service);

      service.updateUser(buildUser({ fullName: 'Jane Smith', photoVersion: 'v2' }));

      expect(service.user()?.fullName).toBe('Jane Smith');
      expect(service.token()).toBe('jwt-token');
      expect(JSON.parse(localStorage.getItem(SESSION_STORAGE_KEY)!).user.photoVersion).toBe('v2');
      expect(service.rememberedUser()?.photoVersion).toBe('v2');
    });

    it('ignores another user (an administrator editing someone else)', () => {
      const service = createService();
      signIn(service);

      service.updateUser(buildUser({ id: 'user-2', fullName: 'Somebody Else' }));

      expect(service.user()?.fullName).toBe('Jane Doe');
      expect(service.rememberedUser()?.fullName).toBe('Jane Doe');
    });
  });
});
