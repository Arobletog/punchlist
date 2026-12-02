import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { buildTask } from '../../../../testing/fixtures';
import { TasksApi } from './tasks-api';
import { TasksStore, sortTasks } from './tasks-store';

describe('TasksStore', () => {
  const api = { list: vi.fn(), create: vi.fn(), update: vi.fn(), delete: vi.fn() };
  let store: TasksStore;

  beforeEach(() => {
    vi.resetAllMocks();
    TestBed.configureTestingModule({
      providers: [TasksStore, { provide: TasksApi, useValue: api }],
    });
    store = TestBed.inject(TasksStore);
  });

  async function loadWith(...tasks: ReturnType<typeof buildTask>[]): Promise<void> {
    api.list.mockReturnValue(of(tasks));
    await store.load();
  }

  it('is loading until the first load finishes', async () => {
    expect(store.loading()).toBe(true);

    await loadWith(buildTask());

    expect(store.loading()).toBe(false);
    expect(store.loadError()).toBeNull();
    expect(store.tasks()).toHaveLength(1);
  });

  it('exposes a readable message when loading fails', async () => {
    api.list.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 0 })));

    await store.load();

    expect(store.loading()).toBe(false);
    expect(store.loadError()).toContain('Cannot reach the server');
    expect(store.tasks()).toEqual([]);
  });

  it('counts tasks per status', async () => {
    await loadWith(
      buildTask({ id: '1', status: 'Pending' }),
      buildTask({ id: '2', status: 'Completed' }),
      buildTask({ id: '3', status: 'Completed' }),
    );

    expect(store.counts()).toEqual({ All: 3, Pending: 1, InProgress: 0, Completed: 2 });
  });

  it('adds a created task in due-date order', async () => {
    await loadWith(buildTask({ id: '1', dueDate: '2026-03-01' }));
    api.create.mockReturnValue(of(buildTask({ id: '2', dueDate: '2026-02-01' })));

    await store.create({ title: 'Sooner', description: null, dueDate: '2026-02-01' });

    expect(store.tasks().map((task) => task.id)).toEqual(['2', '1']);
  });

  it('replaces an updated task', async () => {
    await loadWith(buildTask({ id: '1' }), buildTask({ id: '2' }));
    api.update.mockReturnValue(of(buildTask({ id: '1', title: 'Renamed', status: 'Completed' })));

    await store.update('1', {
      title: 'Renamed',
      description: null,
      dueDate: null,
      status: 'Completed',
    });

    expect(store.tasks().find((task) => task.id === '1')?.title).toBe('Renamed');
    expect(store.tasks()).toHaveLength(2);
  });

  it('removes a deleted task', async () => {
    await loadWith(buildTask({ id: '1' }), buildTask({ id: '2' }));
    api.delete.mockReturnValue(of(undefined));

    await store.remove('1');

    expect(store.tasks().map((task) => task.id)).toEqual(['2']);
  });

  it('keeps the list unchanged and rethrows when a change fails', async () => {
    await loadWith(buildTask({ id: '1' }));
    api.delete.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 500 })));

    await expect(store.remove('1')).rejects.toBeInstanceOf(HttpErrorResponse);

    expect(store.tasks()).toHaveLength(1);
  });
});

describe('sortTasks', () => {
  it('orders by due date, then newest first, with undated tasks last', () => {
    const sorted = sortTasks([
      buildTask({ id: 'undated-old', createdAt: '2026-01-01T00:00:00Z' }),
      buildTask({ id: 'undated-new', createdAt: '2026-01-02T00:00:00Z' }),
      buildTask({ id: 'later', dueDate: '2026-03-01' }),
      buildTask({ id: 'sooner', dueDate: '2026-02-01' }),
    ]);

    expect(sorted.map((task) => task.id)).toEqual([
      'sooner',
      'later',
      'undated-new',
      'undated-old',
    ]);
  });
});
