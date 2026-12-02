import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth-service';

/** Allows signed-in users only; everyone else is sent to the login page and returned afterwards. */
export const authGuard: CanActivateFn = (_route, state) => {
  const router = inject(Router);

  return inject(AuthService).token() !== null
    ? true
    : router.createUrlTree(['/login'], { queryParams: { returnUrl: state.url } });
};

/** Keeps signed-in users away from the login and register pages. */
export const guestGuard: CanActivateFn = () => {
  const router = inject(Router);

  return inject(AuthService).token() === null ? true : router.createUrlTree(['/tasks']);
};

/**
 * Keeps regular users out of the administration pages. This only tidies the UI: the API checks the
 * role on every request, so bypassing the guard reveals nothing.
 */
export const adminGuard: CanActivateFn = () => {
  const router = inject(Router);

  return inject(AuthService).isAdmin() ? true : router.createUrlTree(['/tasks']);
};
