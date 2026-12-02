import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { toApiError } from '../../../core/http/api-error';
import {
  CreateTaskRequest,
  Task,
  TaskStatus,
  UpdateTaskRequest,
} from '../../../core/models/task.models';
import { TasksApi } from './tasks-api';

export type TaskFilter = TaskStatus | 'All';

/**
 * State of the tasks page. Components read signals and call the methods below; they never touch
 * HttpClient or mutate the list themselves. Provided by the page component, so the state is
 * discarded when the user leaves (for example on sign out).
 */
@Injectable()
export class TasksStore {
  private readonly api = inject(TasksApi);

  private readonly items = signal<Task[]>([]);
  private readonly loadingState = signal(true);
  private readonly loadErrorState = signal<string | null>(null);

  readonly tasks = this.items.asReadonly();
  readonly loading = this.loadingState.asReadonly();
  readonly loadError = this.loadErrorState.asReadonly();

  readonly counts = computed<Record<TaskFilter, number>>(() => {
    const tasks = this.items();
    const count = (status: TaskStatus) => tasks.filter((task) => task.status === status).length;

    return {
      All: tasks.length,
      Pending: count('Pending'),
      InProgress: count('InProgress'),
      Completed: count('Completed'),
    };
  });

  async load(): Promise<void> {
    this.loadingState.set(true);
    this.loadErrorState.set(null);

    try {
      this.items.set(sortTasks(await firstValueFrom(this.api.list())));
    } catch (error) {
      this.loadErrorState.set(toApiError(error).message);
    } finally {
      this.loadingState.set(false);
    }
  }

  async create(request: CreateTaskRequest): Promise<Task> {
    const created = await firstValueFrom(this.api.create(request));

    this.items.update((tasks) => sortTasks([...tasks, created]));
    return created;
  }

  async update(id: string, request: UpdateTaskRequest): Promise<Task> {
    const updated = await firstValueFrom(this.api.update(id, request));

    this.items.update((tasks) => sortTasks(tasks.map((task) => (task.id === id ? updated : task))));
    return updated;
  }

  async remove(id: string): Promise<void> {
    await firstValueFrom(this.api.delete(id));

    this.items.update((tasks) => tasks.filter((task) => task.id !== id));
  }
}

/** Same order as the API: soonest due date first, undated tasks last, newest first on ties. */
export function sortTasks(tasks: Task[]): Task[] {
  return [...tasks].sort((a, b) => {
    if (a.dueDate !== b.dueDate) {
      if (a.dueDate === null) return 1;
      if (b.dueDate === null) return -1;
      return a.dueDate.localeCompare(b.dueDate);
    }

    return b.createdAt.localeCompare(a.createdAt);
  });
}
