import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Subject, of, throwError } from 'rxjs';
import { buildActivity } from '../../../../testing/fixtures';
import { ActivityRecord } from '../../../shared/activity-log';
import { ActivityApi, PagedResult } from '../data/activity';
import { ActivityLog } from './activity-log';

/** The page: loading, paging and filtering. What the records look like is tested with the shared view. */
describe('ActivityLog', () => {
  const api = { list: vi.fn() };
  let fixture: ComponentFixture<ActivityLog>;
  let element: HTMLElement;

  beforeEach(() => vi.resetAllMocks());

  function page(
    items: ActivityRecord[],
    overrides: Partial<PagedResult<ActivityRecord>> = {},
  ): PagedResult<ActivityRecord> {
    return {
      items,
      page: 1,
      pageSize: 20,
      totalCount: items.length,
      totalPages: items.length ? 1 : 0,
      ...overrides,
    };
  }

  async function render(): Promise<void> {
    TestBed.configureTestingModule({ providers: [{ provide: ActivityApi, useValue: api }] });
    fixture = TestBed.createComponent(ActivityLog);
    element = fixture.nativeElement;
    await fixture.whenStable();
  }

  function sentences(): string[] {
    return Array.from(element.querySelectorAll('.al-what__text')).map((node) =>
      node.textContent!.replace(/\s+/g, ' ').trim(),
    );
  }

  function button(label: string): HTMLButtonElement {
    return Array.from(element.querySelectorAll('button')).find((candidate) =>
      candidate.textContent!.trim().startsWith(label),
    )!;
  }

  async function choose(name: string, value: string): Promise<void> {
    const select = element.querySelector<HTMLSelectElement>(`select[name="${name}"]`)!;
    select.value = value;
    select.dispatchEvent(new Event('change'));
    await fixture.whenStable();
  }

  it('loads the first page without filters and shows it', async () => {
    api.list.mockReturnValue(of(page([buildActivity()])));

    await render();

    expect(api.list).toHaveBeenCalledWith({
      page: 1,
      pageSize: 20,
      action: null,
      entityType: null,
    });
    expect(sentences()).toEqual(['jane@example.com created task Write report']);
    expect(element.querySelector('h1')?.textContent).toBe('Activity log');
  });

  it("offers this application's record types as a filter", async () => {
    api.list.mockReturnValue(of(page([buildActivity()])));

    await render();

    const options = Array.from(element.querySelectorAll('select[name="recordType"] option')).map(
      (o) => o.textContent!.trim(),
    );
    expect(options).toEqual(['All records', 'Tasks', 'Users']);
  });

  it('shows a spinner until the first page arrives', async () => {
    api.list.mockReturnValue(new Subject());

    await render();

    expect(element.querySelector('[role="status"]')?.textContent).toContain('Loading activity');
  });

  it('filters by action and by record type, starting again from the first page', async () => {
    api.list.mockReturnValue(
      of(page([buildActivity()], { page: 3, totalPages: 5, totalCount: 90 })),
    );
    await render();

    await choose('action', 'Deleted');
    expect(api.list).toHaveBeenLastCalledWith({
      page: 1,
      pageSize: 20,
      action: 'Deleted',
      entityType: null,
    });

    await choose('recordType', 'User');
    expect(api.list).toHaveBeenLastCalledWith({
      page: 1,
      pageSize: 20,
      action: 'Deleted',
      entityType: 'User',
    });
  });

  it('clears the filters on request', async () => {
    api.list.mockReturnValue(of(page([])));
    await render();
    await choose('action', 'Deleted');

    button('Clear filters').click();
    await fixture.whenStable();

    expect(api.list).toHaveBeenLastCalledWith({
      page: 1,
      pageSize: 20,
      action: null,
      entityType: null,
    });
    expect(element.querySelector<HTMLSelectElement>('select[name="action"]')!.value).toBe('');
  });

  it('pages through older and newer entries', async () => {
    api.list.mockReturnValue(
      of(page([buildActivity()], { page: 1, totalPages: 3, totalCount: 55 })),
    );
    await render();

    api.list.mockReturnValue(
      of(page([buildActivity()], { page: 2, totalPages: 3, totalCount: 55 })),
    );
    button('Older').click();
    await fixture.whenStable();

    expect(api.list).toHaveBeenLastCalledWith(expect.objectContaining({ page: 2 }));
    expect(element.querySelector('.al-pager')?.textContent).toContain('Page 2 of 3');
  });

  it('refreshes the page it is on', async () => {
    api.list.mockReturnValue(
      of(page([buildActivity()], { page: 2, totalPages: 3, totalCount: 55 })),
    );
    await render();

    button('Refresh').click();
    await fixture.whenStable();

    expect(api.list).toHaveBeenLastCalledWith(expect.objectContaining({ page: 2 }));
  });

  it('retries the page that failed, not the one still on screen', async () => {
    api.list.mockReturnValue(
      of(page([buildActivity()], { page: 1, totalPages: 3, totalCount: 55 })),
    );
    await render();
    api.list.mockReturnValue(throwError(() => new Error('offline')));
    button('Older').click();
    await fixture.whenStable();

    button('Try again').click();
    await fixture.whenStable();

    expect(api.list).toHaveBeenLastCalledWith(expect.objectContaining({ page: 2 }));
  });

  it('shows an error with a retry when the log cannot be loaded', async () => {
    api.list.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 0 })));
    await render();
    expect(element.querySelector('[role="alert"]')?.textContent).toContain(
      "We couldn't load the activity log",
    );

    api.list.mockReturnValue(of(page([buildActivity()])));
    button('Try again').click();
    await fixture.whenStable();

    expect(sentences().length).toBe(1);
  });

  it('ignores a slow answer that was overtaken by a newer request', async () => {
    const slow = new Subject<PagedResult<ActivityRecord>>();
    api.list.mockReturnValueOnce(slow);
    await render();

    api.list.mockReturnValue(of(page([buildActivity({ summary: 'Newest request' })])));
    await choose('action', 'Created');
    slow.next(page([buildActivity({ summary: 'Stale answer' })]));
    slow.complete();
    await fixture.whenStable();

    expect(sentences()).toEqual(['jane@example.com created task Newest request']);
  });
});
