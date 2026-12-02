import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import {
  ACTIVITY_ACTIONS,
  ACTIVITY_ACTION_LABELS,
  ActivityAction,
  ActivityFilter,
  ActivityRecord,
  NO_ACTIVITY_FILTER,
  countryName,
  describeActivity,
  deviceIcon,
  isLocalAddress,
  timeAgo,
} from './activity-log.models';

const ACTION_ICONS: Record<ActivityAction, string> = {
  Created: 'bi-plus-lg',
  Updated: 'bi-pencil',
  Deleted: 'bi-trash3',
  SignedIn: 'bi-box-arrow-in-right',
};

/**
 * Shows an activity log: who did what, when, and from where (address, country, browser, device).
 *
 * It is a presentational component. It is given the records and tells its owner what the user
 * asked for (another page, a filter, a refresh); it never loads anything itself. That is what
 * makes it reusable: any application can feed it from its own API.
 *
 * It expects Bootstrap 5 and Bootstrap Icons to be loaded globally, and the country flags to be
 * served as `<flagsUrl>/<country code>.svg` (the `flag-icons` package has them).
 */
@Component({
  selector: 'app-activity-log-view',
  imports: [DatePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './activity-log-view.html',
  styleUrl: './activity-log-view.scss',
})
export class ActivityLogView {
  /** The records of the current page, newest first. Null while the first page is loading. */
  readonly entries = input.required<ActivityRecord[] | null>();
  readonly totalCount = input(0);
  readonly page = input(1);
  readonly totalPages = input(1);

  /** True while a page is being fetched; the current records stay visible, dimmed. */
  readonly loading = input(false);

  /** A message to show instead of the records when loading failed. */
  readonly error = input<string | null>(null);

  readonly filter = input<ActivityFilter>(NO_ACTIVITY_FILTER);

  /** The kinds of record offered in the filter, e.g. ['Task', 'User']. Empty hides that filter. */
  readonly entityTypes = input<readonly string[]>([]);

  /** Language for country names and relative times. */
  readonly locale = input('en');

  /** Folder the flag images are served from. */
  readonly flagsUrl = input('flags');

  readonly filterChange = output<ActivityFilter>();
  readonly pageChange = output<number>();
  readonly refresh = output<void>();

  protected readonly actions = ACTIVITY_ACTIONS;
  protected readonly actionLabels = ACTIVITY_ACTION_LABELS;
  protected readonly actionIcons = ACTION_ICONS;

  protected readonly hasFilters = computed(
    () => this.filter().action !== null || this.filter().entityType !== null,
  );

  /** Everything the template needs per record, worked out once per change instead of on every check. */
  protected readonly rows = computed(() => {
    const locale = this.locale();
    const flagsUrl = this.flagsUrl();
    const now = new Date();

    return (this.entries() ?? []).map((entry) => {
      const country = countryName(entry.countryCode, locale);

      return {
        entry,
        sentence: describeActivity(entry),
        ago: timeAgo(entry.occurredAt, now, locale),
        country,
        flag: country ? `${flagsUrl}/${entry.countryCode!.toLowerCase()}.svg` : null,
        local: !country && isLocalAddress(entry.ipAddress),
        deviceIcon: deviceIcon(entry.deviceType),
        client: [entry.browser, entry.operatingSystem].filter(Boolean).join(' · ') || null,
      };
    });
  });

  protected setAction(value: string): void {
    this.filterChange.emit({ ...this.filter(), action: (value || null) as ActivityAction | null });
  }

  protected setEntityType(value: string): void {
    this.filterChange.emit({ ...this.filter(), entityType: value || null });
  }

  protected clearFilters(): void {
    this.filterChange.emit(NO_ACTIVITY_FILTER);
  }
}
