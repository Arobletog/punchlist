import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { toApiError } from '../../../core/http/api-error';
import {
  ACTIVITY_ACTIONS,
  ACTIVITY_ACTION_LABELS,
  ACTIVITY_ENTITY_TYPES,
  ActivityAction,
  ActivityApi,
  ActivityEntry,
  PagedResult,
  describeActivity,
} from '../data/activity';

const PAGE_SIZE = 20;

const ACTION_ICONS: Record<ActivityAction, string> = {
  Created: 'bi-plus-lg',
  Updated: 'bi-pencil',
  Deleted: 'bi-trash3',
  SignedIn: 'bi-box-arrow-in-right',
};

/** The activity log: who created, changed or deleted what, and who signed in. Administrators only. */
@Component({
  selector: 'app-activity-log',
  imports: [DatePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './activity-log.html',
})
export class ActivityLog {
  private readonly api = inject(ActivityApi);

  protected readonly actions = ACTIVITY_ACTIONS;
  protected readonly actionLabels = ACTIVITY_ACTION_LABELS;
  protected readonly entityTypes = ACTIVITY_ENTITY_TYPES;
  protected readonly icons = ACTION_ICONS;

  protected readonly action = signal<ActivityAction | null>(null);
  protected readonly entityType = signal<string | null>(null);

  protected readonly result = signal<PagedResult<ActivityEntry> | null>(null);
  protected readonly loading = signal(true);
  protected readonly loadError = signal<string | null>(null);

  protected readonly rows = computed(() =>
    (this.result()?.items ?? []).map((entry) => ({ entry, sentence: describeActivity(entry) })),
  );
  protected readonly hasFilters = computed(() => this.action() !== null || this.entityType() !== null);

  /** Ignores the answer of a request that was overtaken by a newer one (fast filter changes). */
  private latestRequest = 0;

  constructor() {
    void this.load(1);
  }

  protected setAction(value: string): void {
    this.action.set((value || null) as ActivityAction | null);
    void this.load(1);
  }

  protected setEntityType(value: string): void {
    this.entityType.set(value || null);
    void this.load(1);
  }

  protected clearFilters(): void {
    this.action.set(null);
    this.entityType.set(null);
    void this.load(1);
  }

  protected refresh(): Promise<void> {
    return this.load(this.result()?.page ?? 1);
  }

  protected async load(page: number): Promise<void> {
    const request = ++this.latestRequest;

    this.loading.set(true);
    this.loadError.set(null);

    try {
      const result = await firstValueFrom(
        this.api.list({ page, pageSize: PAGE_SIZE, action: this.action(), entityType: this.entityType() }),
      );

      if (request === this.latestRequest) {
        this.result.set(result);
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
