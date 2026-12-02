import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../../environments/environment';
import { ActivityFilter, ActivityRecord } from '../../../shared/activity-log';

/** The kinds of record this application's log talks about. */
export const ACTIVITY_ENTITY_TYPES = ['Task', 'User'] as const;

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export interface ActivityQuery extends ActivityFilter {
  page: number;
  pageSize: number;
}

/**
 * Thin HTTP gateway to this application's activity log endpoint. Holds no state. This is the only
 * piece another application has to write to use the shared activity log view.
 */
@Injectable({ providedIn: 'root' })
export class ActivityApi {
  private readonly http = inject(HttpClient);

  list(query: ActivityQuery): Observable<PagedResult<ActivityRecord>> {
    let params = new HttpParams().set('page', query.page).set('pageSize', query.pageSize);

    if (query.action) {
      params = params.set('action', query.action);
    }

    if (query.entityType) {
      params = params.set('entityType', query.entityType);
    }

    return this.http.get<PagedResult<ActivityRecord>>(`${environment.apiUrl}/activity-log`, {
      params,
    });
  }
}
