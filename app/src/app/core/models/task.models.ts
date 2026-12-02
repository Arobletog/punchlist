export const TASK_STATUSES = ['Pending', 'InProgress', 'Completed'] as const;

export type TaskStatus = (typeof TASK_STATUSES)[number];

export const TASK_STATUS_LABELS: Record<TaskStatus, string> = {
  Pending: 'Pending',
  InProgress: 'In progress',
  Completed: 'Completed',
};

export interface Task {
  id: string;
  title: string;
  description: string | null;
  status: TaskStatus;
  /** Calendar date in `yyyy-MM-dd` format, without a time zone. */
  dueDate: string | null;
  createdAt: string;
  updatedAt: string;
}

export interface CreateTaskRequest {
  title: string;
  description: string | null;
  dueDate: string | null;
}

export interface UpdateTaskRequest extends CreateTaskRequest {
  status: TaskStatus;
}
