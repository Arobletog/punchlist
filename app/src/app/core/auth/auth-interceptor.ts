import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ToastService } from '../notifications/toast-service';
import { AuthService } from './auth-service';

const AUTH_ENDPOINTS = `${environment.apiUrl}/auth/`;

/**
 * Attaches the bearer token to API calls and ends the session when the API rejects it.
 * The token is only ever sent to our own API, never to third-party URLs.
 */
export const authInterceptor: HttpInterceptorFn = (request, next) => {
  const auth = inject(AuthService);
  const router = inject(Router);
  const toasts = inject(ToastService);

  const isApiCall = request.url.startsWith(environment.apiUrl);
  const isAuthCall = request.url.startsWith(AUTH_ENDPOINTS);
  const token = isApiCall && !isAuthCall ? auth.token() : null;

  const authorized = token
    ? request.clone({ setHeaders: { Authorization: `Bearer ${token}` } })
    : request;

  return next(authorized).pipe(
    catchError((error: unknown) => {
      // A 401 on login just means wrong credentials; anywhere else the session is no longer valid.
      const sessionRejected =
        error instanceof HttpErrorResponse && error.status === 401 && isApiCall && !isAuthCall;

      // Several requests can be in flight when the session ends; only the first one reacts.
      if (sessionRejected && auth.token()) {
        const returnUrl = router.url;

        auth.logout();
        toasts.error('Your session has expired. Please sign in again.');
        void router.navigate(['/login'], { queryParams: { returnUrl } });
      }

      return throwError(() => error);
    }),
  );
};
