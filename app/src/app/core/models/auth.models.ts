export const USER_ROLES = ['User', 'Admin'] as const;

export type UserRole = (typeof USER_ROLES)[number];

export const USER_ROLE_LABELS: Record<UserRole, string> = {
  User: 'User',
  Admin: 'Administrator',
};

export interface User {
  id: string;
  email: string;
  fullName: string;
  role: UserRole;
  /** False until the user opens the link sent to their email. Unconfirmed users cannot sign in. */
  isEmailConfirmed: boolean;
  /** Null when the user has no photo. Changes with every upload (see `photoUrl`). */
  photoVersion: string | null;
  createdAt: string;
}

/** Response of the login endpoint. */
export interface AuthSession {
  accessToken: string;
  expiresAtUtc: string;
  user: User;
}

export interface LoginRequest {
  email: string;
  password: string;
}

export interface RegisterRequest {
  email: string;
  fullName: string;
  password: string;
}

/** What the login page keeps about the last person who signed in on this browser. */
export type RememberedUser = Pick<User, 'id' | 'email' | 'fullName' | 'photoVersion'>;

export interface CreateUserRequest {
  email: string;
  fullName: string;
  password: string;
  role: UserRole;
}

export interface UpdateUserRequest {
  email: string;
  fullName: string;
  role: UserRole;
  /** Null keeps the current password. */
  password: string | null;
}
