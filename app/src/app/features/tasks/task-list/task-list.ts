import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { AuthService } from '../../../core/auth/auth-service';
import { ApiError, toApiError } from '../../../core/http/api-error';
import { TASK_STATUS_LABELS, Task, UpdateTaskRequest } from '../../../core/models/task.models';
import { ToastService } from '../../../core/notifications/toast-service';
import { ConfirmDialog } from '../../../shared/ui/confirm-dialog';
import { TaskFilter, TasksStore } from '../data/tasks-store';
import { TaskCard } from '../task-card/task-card';
import { TaskFormDialog } from '../task-form-dialog/task-form-dialog';

interface FilterOption {
  value: TaskFilter;
  label: string;
}

const FILTERS: FilterOption[] = [
  { value: 'All', label: 'All' },
  { value: 'Pending', label: TASK_STATUS_LABELS.Pending },
  { value: 'InProgress', label: TASK_STATUS_LABELS.InProgress },
  { value: 'Completed', label: TASK_STATUS_LABELS.Completed },
];

/** The tasks page: orchestrates the store, the dialogs and user feedback. */
@Component({
  selector: 'app-task-list',
  imports: [TaskCard, TaskFormDialog, ConfirmDialog],
  providers: [TasksStore],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './task-list.html',
})
export class TaskList {
  private readonly toasts = inject(ToastService);
  protected readonly store = inject(TasksStore);
  protected readonly user = inject(AuthService).user;

  protected readonly filters = FILTERS;
  protected readonly filter = signal<TaskFilter>('All');
  protected readonly search = signal('');

  /** `undefined`: form closed. `null`: creating. A task: editing that task. */
  protected readonly editing = signal<Task | null | undefined>(undefined);
  protected readonly saving = signal(false);
  protected readonly saveError = signal<ApiError | null>(null);

  protected readonly pendingDelete = signal<Task | null>(null);
  protected readonly deleting = signal(false);

  /** Ids of the tasks whose completion toggle is in flight. */
  protected readonly toggling = signal<ReadonlySet<string>>(new Set());

  protected readonly firstName = computed(() => this.user()?.fullName.split(' ')[0] ?? '');

  protected readonly visibleTasks = computed(() => {
    const filter = this.filter();
    const term = this.search().trim().toLowerCase();

    return this.store
      .tasks()
      .filter(
        (task) =>
          (filter === 'All' || task.status === filter) &&
          (term === '' ||
            task.title.toLowerCase().includes(term) ||
            (task.description ?? '').toLowerCase().includes(term)),
      );
  });

  constructor() {
    void this.store.load();
  }

  protected openCreate(): void {
    this.saveError.set(null);
    this.editing.set(null);
  }

  protected openEdit(task: Task): void {
    this.saveError.set(null);
    this.editing.set(task);
  }

  protected closeForm(): void {
    this.editing.set(undefined);
  }

  protected async save(request: UpdateTaskRequest): Promise<void> {
    const task = this.editing();

    this.saving.set(true);
    this.saveError.set(null);

    try {
      if (task) {
        await this.store.update(task.id, request);
        this.toasts.success('Task updated.');
      } else {
        const { title, description, dueDate } = request;
        await this.store.create({ title, description, dueDate });
        this.toasts.success('Task created.');
      }

      this.closeForm();
    } catch (error) {
      this.saveError.set(toApiError(error));
    } finally {
      this.saving.set(false);
    }
  }

  protected async toggleCompleted(task: Task): Promise<void> {
    const status = task.status === 'Completed' ? 'Pending' : 'Completed';

    this.toggling.update((ids) => new Set(ids).add(task.id));

    try {
      await this.store.update(task.id, {
        title: task.title,
        description: task.description,
        dueDate: task.dueDate,
        status,
      });
    } catch (error) {
      this.toasts.error(toApiError(error).message);
    } finally {
      this.toggling.update((ids) => {
        const remaining = new Set(ids);
        remaining.delete(task.id);

        return remaining;
      });
    }
  }

  protected async confirmDelete(): Promise<void> {
    const task = this.pendingDelete();

    if (!task) {
      return;
    }

    this.deleting.set(true);

    try {
      await this.store.remove(task.id);
      this.toasts.success('Task deleted.');
    } catch (error) {
      this.toasts.error(toApiError(error).message);
    } finally {
      this.deleting.set(false);
      this.pendingDelete.set(null);
    }
  }

  protected cancelDelete(): void {
    if (!this.deleting()) {
      this.pendingDelete.set(null);
    }
  }

  protected clearFilters(): void {
    this.filter.set('All');
    this.search.set('');
  }
}
