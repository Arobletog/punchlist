import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { environment } from '../../../environments/environment';
import { ToastService } from '../notifications/toast-service';
import { authInterceptor } from './auth-interceptor';
import { AuthService } from './auth-service';

describe('authInterceptor', () => {
  let http: HttpClient;
  let backend: HttpTestingController;
  let navigate: ReturnType<typeof vi.spyOn>;
  const auth = { token: vi.fn<() => string | null>(), logout: vi.fn() };
  const toasts = { error: vi.fn() };

  beforeEach(() => {
    vi.clearAllMocks();
    auth.token.mockReturnValue('jwt-token');

    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
        { provide: AuthService, useValue: auth },
        { provide: ToastService, useValue: toasts },
      ],
    });

    http = TestBed.inject(HttpClient);
    backend = TestBed.inject(HttpTestingController);
    navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
  });

  afterEach(() => backend.verify());

  it('adds the bearer token to API calls', () => {
    http.get(`${environment.apiUrl}/tasks`).subscribe();

    const request = backend.expectOne(`${environment.apiUrl}/tasks`);
    expect(request.request.headers.get('Authorization')).toBe('Bearer jwt-token');
    request.flush([]);
  });

  it('does not add a header when signed out', () => {
    auth.token.mockReturnValue(null);

    http.get(`${environment.apiUrl}/tasks`).subscribe();

    const request = backend.expectOne(`${environment.apiUrl}/tasks`);
    expect(request.request.headers.has('Authorization')).toBe(false);
    request.flush([]);
  });

  it('never sends the token to other hosts or to the auth endpoints', () => {
    http.get('https://example.com/data').subscribe();
    http.post(`${environment.apiUrl}/auth/login`, {}).subscribe();

    const external = backend.expectOne('https://example.com/data');
    const login = backend.expectOne(`${environment.apiUrl}/auth/login`);
    expect(external.request.headers.has('Authorization')).toBe(false);
    expect(login.request.headers.has('Authorization')).toBe(false);
    external.flush({});
    login.flush({});
  });

  it('ends the session and goes to login when the API answers 401', () => {
    http.get(`${environment.apiUrl}/tasks`).subscribe({ error: () => undefined });

    backend
      .expectOne(`${environment.apiUrl}/tasks`)
      .flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(auth.logout).toHaveBeenCalled();
    expect(toasts.error).toHaveBeenCalled();
    expect(navigate).toHaveBeenCalledWith(['/login'], { queryParams: { returnUrl: '/' } });
  });

  it('reacts once when several requests are refused at the same time', () => {
    auth.logout.mockImplementation(() => auth.token.mockReturnValue(null));
    http.get(`${environment.apiUrl}/tasks`).subscribe({ error: () => undefined });
    http.get(`${environment.apiUrl}/users/me`).subscribe({ error: () => undefined });

    backend
      .expectOne(`${environment.apiUrl}/tasks`)
      .flush(null, { status: 401, statusText: 'Unauthorized' });
    backend
      .expectOne(`${environment.apiUrl}/users/me`)
      .flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(auth.logout).toHaveBeenCalledTimes(1);
    expect(toasts.error).toHaveBeenCalledTimes(1);
    expect(navigate).toHaveBeenCalledTimes(1);
  });

  it('treats a 401 from login as wrong credentials, not as an expired session', () => {
    http.post(`${environment.apiUrl}/auth/login`, {}).subscribe({ error: () => undefined });

    backend
      .expectOne(`${environment.apiUrl}/auth/login`)
      .flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(auth.logout).not.toHaveBeenCalled();
    expect(navigate).not.toHaveBeenCalled();
  });

  it('passes other errors through untouched', () => {
    let status = 0;
    http
      .get(`${environment.apiUrl}/tasks`)
      .subscribe({ error: (error) => (status = error.status) });

    backend
      .expectOne(`${environment.apiUrl}/tasks`)
      .flush(null, { status: 500, statusText: 'Server Error' });

    expect(status).toBe(500);
    expect(auth.logout).not.toHaveBeenCalled();
  });
});
