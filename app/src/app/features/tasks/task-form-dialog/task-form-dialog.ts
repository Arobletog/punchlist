import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  input,
  output,
} from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ApiError } from '../../../core/http/api-error';
import {
  TASK_STATUSES,
  TASK_STATUS_LABELS,
  Task,
  TaskStatus,
  UpdateTaskRequest,
} from '../../../core/models/task.models';
import {
  applyServerErrors,
  controlError,
  formLevelError,
} from '../../../shared/forms/control-error';
import { Modal } from '../../../shared/ui/modal';
import { todayIso } from '../../../shared/utils/dates';

/**
 * Create/edit form shown in a modal. It only collects and validates input: saving is delegated
 * to the parent through `saved`, and the outcome comes back through `saving` and `error`.
 */
@Component({
  selector: 'app-task-form-dialog',
  imports: [ReactiveFormsModule, Modal],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './task-form-dialog.html',
})
export class TaskFormDialog {
  /** The task being edited, or null to create a new one. */
  readonly task = input<Task | null>(null);
  readonly saving = input(false);
  readonly error = input<ApiError | null>(null);

  readonly saved = output<UpdateTaskRequest>();
  readonly cancelled = output<void>();

  protected readonly statuses = TASK_STATUSES;
  protected readonly statusLabels = TASK_STATUS_LABELS;
  protected readonly today = todayIso();
  protected readonly controlError = controlError;
  protected readonly isEdit = computed(() => this.task() !== null);

  protected readonly form = inject(FormBuilder).nonNullable.group({
    title: ['', [Validators.required, Validators.maxLength(150)]],
    description: ['', Validators.maxLength(2000)],
    status: ['Pending' as TaskStatus],
    dueDate: [''],
  });

  protected readonly formError = computed(() => formLevelError(this.form.controls, this.error()));

  constructor() {
    effect(() => {
      const task = this.task();

      this.form.reset({
        title: task?.title ?? '',
        description: task?.description ?? '',
        status: task?.status ?? 'Pending',
        dueDate: task?.dueDate ?? '',
      });
    });

    effect(() => applyServerErrors(this.form.controls, this.error()?.fieldErrors ?? {}));
  }

  protected submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const { title, description, status, dueDate } = this.form.getRawValue();

    this.saved.emit({
      title: title.trim(),
      description: description.trim() || null,
      status,
      dueDate: dueDate || null,
    });
  }

  protected cancel(): void {
    if (!this.saving()) {
      this.cancelled.emit();
    }
  }
}
