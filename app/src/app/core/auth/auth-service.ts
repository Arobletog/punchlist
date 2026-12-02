import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Observable, tap } from 'rxjs';
import { environment } from '../../../environments/environment';
import {
  AuthSession,
  LoginRequest,
  RegisterRequest,
  RememberedUser,
  User,
} from '../models/auth.models';

const SESSION_KEY = 'taskmanager.session';
const REMEMBERED_USER_KEY = 'taskmanager.lastUser';

/**
 * Owns the authentication state. The session lives in a signal (single source of truth for the UI)
 * and is mirrored to localStorage so a page refresh keeps the user signed in.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly url = `${environment.apiUrl}/auth`;
  private readonly session = signal<AuthSession | null>(readStoredSession());
  private readonly lastUser = signal<RememberedUser | null>(
    readStored<RememberedUser>(REMEMBERED_USER_KEY),
  );

  readonly user = computed(() => this.session()?.user ?? null);
  readonly isAuthenticated = computed(() => this.session() !== null);
  readonly isAdmin = computed(() => this.user()?.role === 'Admin');

  /**
   * The last person who signed in on this browser. It outlives the session so the login page can
   * greet them with their name and photo. It holds no credentials.
   */
  readonly rememberedUser = this.lastUser.asReadonly();

  /** The access token, or null when signed out or when the token has expired. */
  token(): string | null {
    const session = this.session();

    if (session && isExpired(session)) {
      this.logout();
      return null;
    }

    return session?.accessToken ?? null;
  }

  login(request: LoginRequest): Observable<AuthSession> {
    return this.http.post<AuthSession>(`${this.url}/login`, request).pipe(
      tap((session) => {
        this.setSession(session);
        this.remember(session.user);
      }),
    );
  }

  /** Creates the account. It cannot sign in until its email address is confirmed. */
  register(request: RegisterRequest): Observable<User> {
    return this.http.post<User>(`${this.url}/register`, request);
  }

  confirmEmail(userId: string, token: string): Observable<void> {
    return this.http.post<void>(`${this.url}/confirm-email`, { userId, token });
  }

  resendConfirmation(email: string): Observable<void> {
    return this.http.post<void>(`${this.url}/resend-confirmation`, { email });
  }

  /** Has a reset link emailed. Succeeds whether or not the address belongs to an account. */
  forgotPassword(email: string): Observable<void> {
    return this.http.post<void>(`${this.url}/forgot-password`, { email });
  }

  resetPassword(userId: string, token: string, newPassword: string): Observable<void> {
    return this.http.post<void>(`${this.url}/reset-password`, { userId, token, newPassword });
  }

  /** Replaces the signed-in user's details after they changed their profile or photo. */
  updateUser(user: User): void {
    const session = this.session();

    if (session && session.user.id === user.id) {
      this.setSession({ ...session, user });
      this.remember(user);
    }
  }

  logout(): void {
    this.setSession(null);
  }

  /** "Not you?" on the login page. */
  forgetUser(): void {
    this.lastUser.set(null);
    store(REMEMBERED_USER_KEY, null);
  }

  private remember({ id, email, fullName, photoVersion }: User): void {
    const remembered: RememberedUser = { id, email, fullName, photoVersion };

    this.lastUser.set(remembered);
    store(REMEMBERED_USER_KEY, remembered);
  }

  private setSession(session: AuthSession | null): void {
    this.session.set(session);
    store(SESSION_KEY, session);
  }
}

function store(key: string, value: unknown): void {
  try {
    if (value === null) {
      localStorage.removeItem(key);
    } else {
      localStorage.setItem(key, JSON.stringify(value));
    }
  } catch {
    // Storage can be unavailable (private mode, blocked site data). The in-memory state still works.
  }
}

function readStored<T>(key: string): T | null {
  try {
    const raw = localStorage.getItem(key);

    return raw ? (JSON.parse(raw) as T) : null;
  } catch {
    return null;
  }
}

function readStoredSession(): AuthSession | null {
  const session = readStored<AuthSession>(SESSION_KEY);

  return session && !isExpired(session) ? session : null;
}

function isExpired(session: AuthSession): boolean {
  return new Date(session.expiresAtUtc).getTime() <= Date.now();
}
