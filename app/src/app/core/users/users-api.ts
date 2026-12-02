import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { CreateUserRequest, UpdateUserRequest, User } from '../models/auth.models';

/** Thin HTTP gateway to the users endpoints. Holds no state. */
@Injectable({ providedIn: 'root' })
export class UsersApi {
  private readonly http = inject(HttpClient);
  private readonly url = `${environment.apiUrl}/users`;

  /** The signed-in user as the server knows them now. */
  me(): Observable<User> {
    return this.http.get<User>(`${this.url}/me`);
  }

  /** Updates the signed-in user's own profile. */
  updateProfile(fullName: string): Observable<User> {
    return this.http.put<User>(`${this.url}/me`, { fullName });
  }

  /** Uploads or replaces a photo: your own, or anyone's for administrators. */
  uploadPhoto(userId: string, photo: File): Observable<User> {
    const form = new FormData();
    form.append('photo', photo, photo.name);

    return this.http.put<User>(`${this.url}/${userId}/photo`, form);
  }

  removePhoto(userId: string): Observable<User> {
    return this.http.delete<User>(`${this.url}/${userId}/photo`);
  }

  // Administration (administrators only).

  list(): Observable<User[]> {
    return this.http.get<User[]>(this.url);
  }

  create(request: CreateUserRequest): Observable<User> {
    return this.http.post<User>(this.url, request);
  }

  update(id: string, request: UpdateUserRequest): Observable<User> {
    return this.http.put<User>(`${this.url}/${id}`, request);
  }

  delete(id: string): Observable<void> {
    return this.http.delete<void>(`${this.url}/${id}`);
  }
}
