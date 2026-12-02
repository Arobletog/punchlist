import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { environment } from '../../../../environments/environment';
import { ActivityApi } from './activity';

describe('ActivityApi', () => {
  let api: ActivityApi;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    api = TestBed.inject(ActivityApi);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('asks for a page, leaving out filters that are not set', () => {
    api.list({ page: 2, pageSize: 20, action: null, entityType: null }).subscribe();

    const request = http.expectOne(
      (candidate) => candidate.url === `${environment.apiUrl}/activity-log`,
    );
    expect(request.request.params.keys().sort()).toEqual(['page', 'pageSize']);
    expect(request.request.params.get('page')).toBe('2');
    expect(request.request.params.get('pageSize')).toBe('20');
    request.flush({ items: [], page: 2, pageSize: 20, totalCount: 0, totalPages: 0 });
  });

  it('sends the filters that are set', () => {
    api.list({ page: 1, pageSize: 20, action: 'Deleted', entityType: 'User' }).subscribe();

    const request = http.expectOne(
      (candidate) => candidate.url === `${environment.apiUrl}/activity-log`,
    );
    expect(request.request.params.get('action')).toBe('Deleted');
    expect(request.request.params.get('entityType')).toBe('User');
    request.flush({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 });
  });
});
