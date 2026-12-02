import { TestBed } from '@angular/core/testing';
import {
  ActivatedRouteSnapshot,
  GuardResult,
  Router,
  RouterStateSnapshot,
  UrlTree,
  provideRouter,
} from '@angular/router';
import { adminGuard, authGuard, guestGuard } from './auth-guards';
import { AuthService } from './auth-service';

describe('route guards', () => {
  let token: string | null;
  let isAdmin: boolean;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: AuthService, useValue: { token: () => token, isAdmin: () => isAdmin } },
      ],
    });
  });

  function run(guard: typeof authGuard, url: string): GuardResult {
    return TestBed.runInInjectionContext(
      () => guard({} as ActivatedRouteSnapshot, { url } as RouterStateSnapshot) as GuardResult,
    );
  }

  function serialize(result: GuardResult): string {
    return TestBed.inject(Router).serializeUrl(result as UrlTree);
  }

  describe('authGuard', () => {
    it('lets signed-in users through', () => {
      token = 'jwt-token';

      expect(run(authGuard, '/tasks')).toBe(true);
    });

    it('redirects anonymous users to login, remembering where they were going', () => {
      token = null;

      expect(serialize(run(authGuard, '/tasks'))).toBe('/login?returnUrl=%2Ftasks');
    });
  });

  describe('guestGuard', () => {
    it('lets anonymous users reach the login page', () => {
      token = null;

      expect(run(guestGuard, '/login')).toBe(true);
    });

    it('sends signed-in users to their tasks', () => {
      token = 'jwt-token';

      expect(serialize(run(guestGuard, '/login'))).toBe('/tasks');
    });
  });

  describe('adminGuard', () => {
    it('lets administrators reach the administration pages', () => {
      isAdmin = true;

      expect(run(adminGuard, '/users')).toBe(true);
    });

    it('sends regular users back to their tasks', () => {
      isAdmin = false;

      expect(serialize(run(adminGuard, '/users'))).toBe('/tasks');
    });
  });
});
