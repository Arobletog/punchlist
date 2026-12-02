import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Task } from '../../../core/models/task.models';
import { buildTask } from '../../../../testing/fixtures';
import { TaskCard } from './task-card';

describe('TaskCard', () => {
  let fixture: ComponentFixture<TaskCard>;
  let element: HTMLElement;

  async function render(task: Task): Promise<void> {
    fixture = TestBed.createComponent(TaskCard);
    fixture.componentRef.setInput('task', task);
    await fixture.whenStable();
    element = fixture.nativeElement;
  }

  it('shows the title, description and status', async () => {
    await render(buildTask({ description: 'Quarterly numbers', status: 'InProgress' }));

    expect(element.querySelector('.task-title')?.textContent).toContain('Write report');
    expect(element.querySelector('.task-description')?.textContent).toContain('Quarterly numbers');
    expect(element.querySelector('.status-badge')?.textContent?.trim()).toBe('In progress');
  });

  it('flags a past due date as overdue', async () => {
    await render(buildTask({ dueDate: '2020-01-01' }));

    expect(element.querySelector('.due-date--overdue')).not.toBeNull();
  });

  it('does not flag completed or future tasks as overdue', async () => {
    await render(buildTask({ dueDate: '2020-01-01', status: 'Completed' }));
    expect(element.querySelector('.due-date--overdue')).toBeNull();

    await render(buildTask({ dueDate: '2999-01-01' }));
    expect(element.querySelector('.due-date--overdue')).toBeNull();
  });

  it('emits the user intentions', async () => {
    await render(buildTask());
    const emitted: string[] = [];
    fixture.componentInstance.toggleCompleted.subscribe(() => emitted.push('toggle'));
    fixture.componentInstance.edit.subscribe(() => emitted.push('edit'));
    fixture.componentInstance.remove.subscribe(() => emitted.push('remove'));

    element.querySelector<HTMLButtonElement>('.task-check')!.click();
    element.querySelector<HTMLButtonElement>('[aria-label="Edit task"]')!.click();
    element.querySelector<HTMLButtonElement>('[aria-label="Delete task"]')!.click();

    expect(emitted).toEqual(['toggle', 'edit', 'remove']);
  });

  it('disables its actions while busy', async () => {
    await render(buildTask());
    fixture.componentRef.setInput('busy', true);
    await fixture.whenStable();

    const buttons = Array.from(element.querySelectorAll('button'));
    expect(buttons.every((button) => button.disabled)).toBe(true);
  });
});
