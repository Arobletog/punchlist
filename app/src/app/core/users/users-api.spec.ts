import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { environment } from '../../../environments/environment';
import { buildUser } from '../../../testing/fixtures';
import { UsersApi } from './users-api';

describe('UsersApi', () => {
  const url = `${environment.apiUrl}/users`;
  let api: UsersApi;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    api = TestBed.inject(UsersApi);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('updates the signed-in user through /users/me', () => {
    api.updateProfile('Jane Smith').subscribe();

    const request = http.expectOne(`${url}/me`);
    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({ fullName: 'Jane Smith' });
    request.flush(buildUser());
  });

  it('uploads a photo as multipart form data under the field the API expects', () => {
    const photo = new File([new Uint8Array(8)], 'me.png', { type: 'image/png' });

    api.uploadPhoto('user-1', photo).subscribe();

    const request = http.expectOne(`${url}/user-1/photo`);
    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toBeInstanceOf(FormData);
    expect((request.request.body as FormData).get('photo')).toEqual(photo);
    request.flush(buildUser({ photoVersion: 'v1' }));
  });

  it('removes a photo', () => {
    api.removePhoto('user-1').subscribe();

    const request = http.expectOne(`${url}/user-1/photo`);
    expect(request.request.method).toBe('DELETE');
    request.flush(buildUser());
  });

  it('lists, creates, updates and deletes users', () => {
    api.list().subscribe();
    expect(http.expectOne(url).request.method).toBe('GET');

    const create = {
      email: 'john@example.com',
      fullName: 'John Roe',
      password: 'Secret123',
      role: 'User' as const,
    };
    api.create(create).subscribe();
    const created = http.expectOne(url);
    expect(created.request.method).toBe('POST');
    expect(created.request.body).toEqual(create);

    const update = {
      email: 'john@example.com',
      fullName: 'John Smith',
      role: 'Admin' as const,
      password: null,
    };
    api.update('user-2', update).subscribe();
    const updated = http.expectOne(`${url}/user-2`);
    expect(updated.request.method).toBe('PUT');
    expect(updated.request.body).toEqual(update);

    api.delete('user-2').subscribe();
    expect(http.expectOne(`${url}/user-2`).request.method).toBe('DELETE');
  });
});
