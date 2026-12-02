import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { TASK_STATUS_LABELS, Task } from '../../../core/models/task.models';
import { todayIso } from '../../../shared/utils/dates';

/** Presentational card for one task. Emits intentions; the page decides what to do with them. */
@Component({
  selector: 'app-task-card',
  imports: [DatePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './task-card.html',
  host: { class: 'd-block h-100' },
})
export class TaskCard {
  readonly task = input.required<Task>();
  readonly busy = input(false);

  readonly toggleCompleted = output<void>();
  readonly edit = output<void>();
  readonly remove = output<void>();

  protected readonly completed = computed(() => this.task().status === 'Completed');
  protected readonly statusLabel = computed(() => TASK_STATUS_LABELS[this.task().status]);

  protected readonly overdue = computed(() => {
    const dueDate = this.task().dueDate;

    return dueDate !== null && !this.completed() && dueDate < todayIso();
  });
}
