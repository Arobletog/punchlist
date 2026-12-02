import { HttpErrorResponse } from '@angular/common/http';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { AuthService } from '../../../core/auth/auth-service';
import { Task } from '../../../core/models/task.models';
import { ToastService } from '../../../core/notifications/toast-service';
import { buildSession, buildTask } from '../../../../testing/fixtures';
import { TasksApi } from '../data/tasks-api';
import { TaskList } from './task-list';

describe('TaskList', () => {
  const api = { list: vi.fn(), create: vi.fn(), update: vi.fn(), delete: vi.fn() };
  const toasts = { success: vi.fn(), error: vi.fn() };
  let fixture: ComponentFixture<TaskList>;
  let element: HTMLElement;

  beforeAll(() => {
    // jsdom does not implement the modal behaviour of <dialog>; opening it inline is enough here.
    HTMLDialogElement.prototype.showModal ??= function (this: HTMLDialogElement) {
      this.setAttribute('open', '');
    };
  });

  beforeEach(() => vi.resetAllMocks());

  async function render(tasks: Task[]): Promise<void> {
    api.list.mockReturnValue(of(tasks));
    await create();
  }

  async function create(): Promise<void> {
    TestBed.configureTestingModule({
      providers: [
        { provide: TasksApi, useValue: api },
        { provide: ToastService, useValue: toasts },
        { provide: AuthService, useValue: { user: signal(buildSession().user) } },
      ],
    });

    fixture = TestBed.createComponent(TaskList);
    element = fixture.nativeElement;
    await fixture.whenStable();
  }

  function titles(): string[] {
    return Array.from(element.querySelectorAll('.task-title')).map((node) =>
      node.textContent!.trim(),
    );
  }

  function button(label: string): HTMLButtonElement {
    const match = Array.from(element.querySelectorAll('button')).find((candidate) =>
      candidate.textContent!.trim().startsWith(label),
    );

    if (!match) {
      throw new Error(`No button starting with "${label}"`);
    }

    return match;
  }

  async function click(target: HTMLElement): Promise<void> {
    target.click();
    await fixture.whenStable();
  }

  it('greets the user and lists their tasks', async () => {
    await render([buildTask({ id: '1', title: 'First' }), buildTask({ id: '2', title: 'Second' })]);

    expect(element.querySelector('.eyebrow')?.textContent).toContain('Hello, Jane');
    expect(titles()).toEqual(['First', 'Second']);
  });

  it('shows an empty state when there are no tasks', async () => {
    await render([]);

    expect(element.textContent).toContain('No tasks yet');
  });

  it('shows the error and retries when loading fails', async () => {
    api.list.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 0 })));
    await create();
    expect(element.textContent).toContain("We couldn't load your tasks");

    api.list.mockReturnValue(of([buildTask({ title: 'Recovered' })]));
    await click(button('Try again'));

    expect(titles()).toEqual(['Recovered']);
  });

  it('filters by status and shows the count for each filter', async () => {
    await render([
      buildTask({ id: '1', title: 'Open', status: 'Pending' }),
      buildTask({ id: '2', title: 'Done', status: 'Completed' }),
    ]);

    expect(button('Completed').textContent).toContain('1');

    await click(button('Completed'));

    expect(titles()).toEqual(['Done']);
  });

  it('filters by search text and can clear the filters', async () => {
    await render([
      buildTask({ id: '1', title: 'Write report' }),
      buildTask({ id: '2', title: 'Call Bob' }),
    ]);
    const search = element.querySelector<HTMLInputElement>('input[type="search"]')!;

    search.value = 'zzz';
    search.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    expect(element.textContent).toContain('No tasks match your filters');

    await click(button('Clear filters'));

    expect(titles()).toHaveLength(2);
  });

  it('creates a task through the dialog', async () => {
    await render([]);
    api.create.mockReturnValue(of(buildTask({ id: 'new', title: 'Brand new' })));

    await click(button('New task'));
    const title = element.querySelector<HTMLInputElement>('#task-title')!;
    title.value = 'Brand new';
    title.dispatchEvent(new Event('input'));
    element.querySelector('dialog form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();

    expect(api.create).toHaveBeenCalledWith({
      title: 'Brand new',
      description: null,
      dueDate: null,
    });
    expect(titles()).toEqual(['Brand new']);
    expect(element.querySelector('dialog')).toBeNull();
    expect(toasts.success).toHaveBeenCalledWith('Task created.');
  });

  it('keeps the dialog open and shows the problem when saving fails', async () => {
    await render([]);
    api.create.mockReturnValue(
      throwError(
        () => new HttpErrorResponse({ status: 400, error: { title: 'Validation failed.' } }),
      ),
    );

    await click(button('New task'));
    const title = element.querySelector<HTMLInputElement>('#task-title')!;
    title.value = 'Brand new';
    title.dispatchEvent(new Event('input'));
    element.querySelector('dialog form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();

    expect(element.querySelector('dialog .alert')?.textContent).toContain('Validation failed.');
  });

  it('marks a task as completed, sending its other fields unchanged', async () => {
    const task = buildTask({ id: '1', description: 'Details', dueDate: '2026-02-01' });
    await render([task]);
    api.update.mockReturnValue(of({ ...task, status: 'Completed' }));

    await click(element.querySelector<HTMLButtonElement>('.task-check')!);

    expect(api.update).toHaveBeenCalledWith('1', {
      title: 'Write report',
      description: 'Details',
      dueDate: '2026-02-01',
      status: 'Completed',
    });
    expect(element.querySelector('.task-card--completed')).not.toBeNull();
  });

  it('deletes a task only after confirmation', async () => {
    await render([buildTask({ id: '1' })]);
    api.delete.mockReturnValue(of(undefined));

    await click(element.querySelector<HTMLButtonElement>('[aria-label="Delete task"]')!);
    expect(api.delete).not.toHaveBeenCalled();
    expect(element.querySelector('dialog')?.textContent).toContain('Write report');

    await click(element.querySelector<HTMLButtonElement>('dialog .btn-danger')!);

    expect(api.delete).toHaveBeenCalledWith('1');
    expect(titles()).toEqual([]);
  });

  it('keeps the task when the deletion is cancelled', async () => {
    await render([buildTask({ id: '1' })]);

    await click(element.querySelector<HTMLButtonElement>('[aria-label="Delete task"]')!);
    await click(element.querySelector<HTMLButtonElement>('dialog .btn-light')!);

    expect(api.delete).not.toHaveBeenCalled();
    expect(titles()).toEqual(['Write report']);
  });
});
