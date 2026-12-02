import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { environment } from '../../../../environments/environment';
import { buildActivity } from '../../../../testing/fixtures';
import { ActivityApi, describeActivity } from './activity';

describe('ActivityApi', () => {
  let api: ActivityApi;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    api = TestBed.inject(ActivityApi);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('asks for a page, leaving out filters that are not set', () => {
    api.list({ page: 2, pageSize: 20, action: null, entityType: null }).subscribe();

    const request = http.expectOne((candidate) => candidate.url === `${environment.apiUrl}/activity-log`);
    expect(request.request.params.keys().sort()).toEqual(['page', 'pageSize']);
    expect(request.request.params.get('page')).toBe('2');
    expect(request.request.params.get('pageSize')).toBe('20');
    request.flush({ items: [], page: 2, pageSize: 20, totalCount: 0, totalPages: 0 });
  });

  it('sends the filters that are set', () => {
    api.list({ page: 1, pageSize: 20, action: 'Deleted', entityType: 'User' }).subscribe();

    const request = http.expectOne((candidate) => candidate.url === `${environment.apiUrl}/activity-log`);
    expect(request.request.params.get('action')).toBe('Deleted');
    expect(request.request.params.get('entityType')).toBe('User');
    request.flush({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 });
  });
});

describe('describeActivity', () => {
  it('says who did what to which record', () => {
    expect(describeActivity(buildActivity({ action: 'Created' }))).toEqual({
      actor: 'jane@example.com',
      verb: 'created task',
      target: 'Write report',
    });
    expect(describeActivity(buildActivity({ action: 'Deleted', entityType: 'User', summary: 'bob@example.com' }))).toEqual({
      actor: 'jane@example.com',
      verb: 'deleted user',
      target: 'bob@example.com',
    });
  });

  it('describes a sign-in with the user as the subject', () => {
    const entry = buildActivity({ action: 'SignedIn', entityType: 'User', summary: 'jane@example.com' });

    expect(describeActivity(entry)).toEqual({ actor: 'jane@example.com', verb: 'signed in', target: null });
  });

  it('describes a user created while nobody was signed in as a registration', () => {
    const entry = buildActivity({
      action: 'Created',
      entityType: 'User',
      summary: 'new@example.com',
      actorId: null,
      actorName: null,
    });

    expect(describeActivity(entry)).toEqual({ actor: 'new@example.com', verb: 'registered', target: null });
  });

  it('attributes an anonymous account change (confirming an email) to the account itself', () => {
    const entry = buildActivity({
      action: 'Updated',
      entityType: 'User',
      summary: 'new@example.com',
      actorId: null,
      actorName: null,
    });

    expect(describeActivity(entry).actor).toBe('new@example.com');
  });

  it('describes a signed-in user changing their own account without repeating their address', () => {
    const entry = buildActivity({
      action: 'Updated',
      entityType: 'User',
      entityId: 'user-1',
      actorId: 'user-1',
      summary: 'jane@example.com',
    });

    expect(describeActivity(entry)).toEqual({
      actor: 'jane@example.com',
      verb: 'updated their account',
      target: null,
    });
  });

  it('still names the user when an administrator changes someone else', () => {
    const entry = buildActivity({
      action: 'Updated',
      entityType: 'User',
      entityId: 'user-2',
      actorId: 'user-1',
      summary: 'bob@example.com',
    });

    expect(describeActivity(entry).target).toBe('bob@example.com');
  });

  it('does not invent an actor for other anonymous changes', () => {
    const entry = buildActivity({ action: 'Created', actorId: null, actorName: null });

    expect(describeActivity(entry).actor).toBe('Someone not signed in');
  });
});
