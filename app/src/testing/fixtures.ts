import { ActivityRecord } from '../app/shared/activity-log';
import { AuthSession, User } from '../app/core/models/auth.models';
import { Task } from '../app/core/models/task.models';

/** Builders for test data. Only the fields a test cares about need to be passed. */
export function buildTask(overrides: Partial<Task> = {}): Task {
  return {
    id: 'task-1',
    title: 'Write report',
    description: null,
    status: 'Pending',
    dueDate: null,
    createdAt: '2026-01-15T10:00:00Z',
    updatedAt: '2026-01-15T10:00:00Z',
    ...overrides,
  };
}

export function buildUser(overrides: Partial<User> = {}): User {
  return {
    id: 'user-1',
    email: 'jane@example.com',
    fullName: 'Jane Doe',
    role: 'User',
    isEmailConfirmed: true,
    photoVersion: null,
    createdAt: '2026-01-15T10:00:00Z',
    ...overrides,
  };
}

export function buildSession(overrides: Partial<AuthSession> = {}): AuthSession {
  return {
    accessToken: 'jwt-token',
    expiresAtUtc: new Date(Date.now() + 60 * 60 * 1000).toISOString(),
    user: buildUser(),
    ...overrides,
  };
}

/** Makes `<dialog appModal>` usable in jsdom, which does not implement its modal behaviour. */
export function polyfillDialog(): void {
  HTMLDialogElement.prototype.showModal ??= function (this: HTMLDialogElement) {
    this.setAttribute('open', '');
  };
}

export const SESSION_STORAGE_KEY = 'taskmanager.session';
export const REMEMBERED_USER_STORAGE_KEY = 'taskmanager.lastUser';

export function buildActivity(overrides: Partial<ActivityRecord> = {}): ActivityRecord {
  return {
    id: 'activity-1',
    occurredAt: '2026-01-15T10:00:00Z',
    action: 'Created',
    entityType: 'Task',
    entityId: 'task-1',
    summary: 'Write report',
    changes: null,
    actorId: 'user-1',
    actorName: 'jane@example.com',
    ipAddress: '203.0.113.7',
    browser: 'Chrome 131',
    operatingSystem: 'Windows 10/11',
    deviceType: 'Desktop',
    countryCode: 'CR',
    userAgent: 'Mozilla/5.0 (Windows NT 10.0; Win64; x64) Chrome/131.0.0.0',
    ...overrides,
  };
}
