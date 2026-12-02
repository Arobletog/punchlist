import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../../environments/environment';

export const ACTIVITY_ACTIONS = ['Created', 'Updated', 'Deleted', 'SignedIn'] as const;

export type ActivityAction = (typeof ACTIVITY_ACTIONS)[number];

export const ACTIVITY_ACTION_LABELS: Record<ActivityAction, string> = {
  Created: 'Created',
  Updated: 'Updated',
  Deleted: 'Deleted',
  SignedIn: 'Signed in',
};

/** The kinds of record the log talks about. */
export const ACTIVITY_ENTITY_TYPES = ['Task', 'User'] as const;

export interface ActivityEntry {
  id: string;
  occurredAt: string;
  action: ActivityAction;
  entityType: string;
  entityId: string | null;
  /** What identifies the record: a task's title, a user's email. */
  summary: string;
  /** For updates: the fields that changed, e.g. "title, status". */
  changes: string | null;
  actorId: string | null;
  /** Null when nobody was signed in (someone registering, for example). */
  actorName: string | null;
}

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export interface ActivityQuery {
  page: number;
  pageSize: number;
  action: ActivityAction | null;
  entityType: string | null;
}

/** Thin HTTP gateway to the activity log endpoint. Holds no state. */
@Injectable({ providedIn: 'root' })
export class ActivityApi {
  private readonly http = inject(HttpClient);

  list(query: ActivityQuery): Observable<PagedResult<ActivityEntry>> {
    let params = new HttpParams().set('page', query.page).set('pageSize', query.pageSize);

    if (query.action) {
      params = params.set('action', query.action);
    }

    if (query.entityType) {
      params = params.set('entityType', query.entityType);
    }

    return this.http.get<PagedResult<ActivityEntry>>(`${environment.apiUrl}/activity-log`, { params });
  }
}

/** An entry as a sentence: "<actor> <verb> <target>". */
export interface ActivitySentence {
  actor: string;
  verb: string;
  /** The record the sentence is about; null when the actor is the subject ("… signed in"). */
  target: string | null;
}

export function describeActivity(entry: ActivityEntry): ActivitySentence {
  const kind = entry.entityType.toLowerCase();

  if (entry.action === 'SignedIn') {
    return { actor: entry.actorName ?? entry.summary, verb: 'signed in', target: null };
  }

  // Nobody is signed in while registering, so the new user is the one who acted.
  if (entry.action === 'Created' && entry.entityType === 'User' && !entry.actorName) {
    return { actor: entry.summary, verb: 'registered', target: null };
  }

  // A user changing their own account (or opening their confirmation link, when nobody is signed in).
  const isOwnAccount = entry.entityType === 'User' && (!entry.actorName || entry.actorId === entry.entityId);

  if (entry.action === 'Updated' && isOwnAccount) {
    return { actor: entry.actorName ?? entry.summary, verb: 'updated their account', target: null };
  }

  const verbs: Record<ActivityAction, string> = {
    Created: 'created',
    Updated: 'updated',
    Deleted: 'deleted',
    SignedIn: 'signed in',
  };

  return {
    actor: entry.actorName ?? 'Someone not signed in',
    verb: `${verbs[entry.action]} ${kind}`,
    target: entry.summary,
  };
}
