import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { toApiError } from '../../../core/http/api-error';
import {
  ActivityFilter,
  ActivityLogView,
  ActivityRecord,
  NO_ACTIVITY_FILTER,
} from '../../../shared/activity-log';
import { ACTIVITY_ENTITY_TYPES, ActivityApi, PagedResult } from '../data/activity';

const PAGE_SIZE = 20;

/**
 * The activity log page (administrators only). It loads the data and holds the page and filter;
 * everything visible is the shared `ActivityLogView`.
 */
@Component({
  selector: 'app-activity-log',
  imports: [ActivityLogView],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="mb-4">
      <p class="eyebrow mb-1">Administration</p>
      <h1 class="page-title">Activity log</h1>
    </section>

    <app-activity-log-view
      [entries]="result()?.items ?? null"
      [totalCount]="result()?.totalCount ?? 0"
      [page]="result()?.page ?? 1"
      [totalPages]="result()?.totalPages ?? 1"
      [loading]="loading()"
      [error]="loadError()"
      [filter]="filter()"
      [entityTypes]="entityTypes"
      (filterChange)="applyFilter($event)"
      (pageChange)="load($event)"
      (refresh)="load(requestedPage)"
    />
  `,
})
export class ActivityLog {
  private readonly api = inject(ActivityApi);

  protected readonly entityTypes = ACTIVITY_ENTITY_TYPES;
  protected readonly filter = signal<ActivityFilter>(NO_ACTIVITY_FILTER);
  protected readonly result = signal<PagedResult<ActivityRecord> | null>(null);
  protected readonly loading = signal(true);
  protected readonly loadError = signal<string | null>(null);

  /** Ignores the answer of a request that was overtaken by a newer one (fast filter changes). */
  private latestRequest = 0;

  /** The page on screen, or the one that failed to load: what "Refresh" and "Try again" repeat. */
  protected requestedPage = 1;

  constructor() {
    void this.load(1);
  }

  protected applyFilter(filter: ActivityFilter): void {
    this.filter.set(filter);
    void this.load(1);
  }

  protected async load(page: number): Promise<void> {
    const request = ++this.latestRequest;

    this.requestedPage = page;

    this.loading.set(true);
    this.loadError.set(null);

    try {
      const result = await firstValueFrom(
        this.api.list({ page, pageSize: PAGE_SIZE, ...this.filter() }),
      );

      if (request === this.latestRequest) {
        this.result.set(result);
        this.requestedPage = result.page;
      }
    } catch (error) {
      if (request === this.latestRequest) {
        this.loadError.set(toApiError(error).message);
      }
    } finally {
      if (request === this.latestRequest) {
        this.loading.set(false);
      }
    }
  }
}
