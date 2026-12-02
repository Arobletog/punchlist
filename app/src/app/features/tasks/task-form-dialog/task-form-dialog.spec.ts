import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Task, UpdateTaskRequest } from '../../../core/models/task.models';
import { buildTask } from '../../../../testing/fixtures';
import { TaskFormDialog } from './task-form-dialog';

describe('TaskFormDialog', () => {
  let fixture: ComponentFixture<TaskFormDialog>;
  let element: HTMLElement;
  let saved: UpdateTaskRequest[];

  beforeAll(() => {
    // jsdom does not implement the modal behaviour of <dialog>; opening it inline is enough here.
    HTMLDialogElement.prototype.showModal ??= function (this: HTMLDialogElement) {
      this.setAttribute('open', '');
    };
  });

  async function render(task: Task | null = null): Promise<void> {
    fixture = TestBed.createComponent(TaskFormDialog);
    fixture.componentRef.setInput('task', task);
    saved = [];
    fixture.componentInstance.saved.subscribe((request) => saved.push(request));
    await fixture.whenStable();
    element = fixture.nativeElement;
  }

  function type(selector: string, value: string): void {
    const input = element.querySelector<HTMLInputElement | HTMLTextAreaElement>(selector)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
  }

  async function submit(): Promise<void> {
    element.querySelector('form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
  }

  it('starts empty when creating and hides the status field', async () => {
    await render();

    expect(element.querySelector('h2')?.textContent).toContain('New task');
    expect(element.querySelector<HTMLInputElement>('#task-title')!.value).toBe('');
    expect(element.querySelector('#task-status')).toBeNull();
  });

  it('is prefilled when editing', async () => {
    await render(
      buildTask({
        title: 'Existing',
        description: 'Details',
        dueDate: '2026-02-01',
        status: 'InProgress',
      }),
    );

    expect(element.querySelector('h2')?.textContent).toContain('Edit task');
    expect(element.querySelector<HTMLInputElement>('#task-title')!.value).toBe('Existing');
    expect(element.querySelector<HTMLTextAreaElement>('#task-description')!.value).toBe('Details');
    expect(element.querySelector<HTMLInputElement>('#task-due-date')!.value).toBe('2026-02-01');
    expect(element.querySelector<HTMLSelectElement>('#task-status')!.value).toBe('InProgress');
  });

  it('does not emit and shows an error when the title is missing', async () => {
    await render();

    await submit();

    expect(saved).toEqual([]);
    expect(element.querySelector('.invalid-feedback')?.textContent).toContain('Title is required.');
  });

  it('emits a trimmed request, sending empty optional fields as null', async () => {
    await render();
    type('#task-title', '  Write report  ');
    type('#task-description', '   ');

    await submit();

    expect(saved).toEqual([
      { title: 'Write report', description: null, status: 'Pending', dueDate: null },
    ]);
  });

  it('shows validation errors returned by the API under the matching field', async () => {
    await render();

    fixture.componentRef.setInput('error', {
      message: 'One or more validation errors occurred.',
      fieldErrors: { dueDate: 'Due date cannot be in the past.' },
      code: null,
    });
    await fixture.whenStable();

    expect(element.querySelector('.invalid-feedback')?.textContent).toContain(
      'Due date cannot be in the past.',
    );
    // The field already explains the problem; a generic alert above the form would only repeat it.
    expect(element.querySelector('.alert')).toBeNull();
  });

  it('shows a failure that belongs to no field above the form', async () => {
    await render();

    fixture.componentRef.setInput('error', {
      message: 'The task was not found.',
      fieldErrors: {},
      code: null,
    });
    await fixture.whenStable();

    expect(element.querySelector('.alert')?.textContent).toContain('The task was not found.');
  });

  it('cannot be cancelled while a save is in flight', async () => {
    await render();
    let cancelled = 0;
    fixture.componentInstance.cancelled.subscribe(() => cancelled++);
    const cancelButton = element.querySelector<HTMLButtonElement>('footer .btn-light')!;

    cancelButton.click();
    fixture.componentRef.setInput('saving', true);
    await fixture.whenStable();
    cancelButton.click();

    expect(cancelled).toBe(1);
  });
});
