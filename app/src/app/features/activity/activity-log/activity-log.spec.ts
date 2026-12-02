import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Subject, of, throwError } from 'rxjs';
import { buildActivity } from '../../../../testing/fixtures';
import { ActivityApi, ActivityEntry, PagedResult } from '../data/activity';
import { ActivityLog } from './activity-log';

describe('ActivityLog', () => {
  const api = { list: vi.fn() };
  let fixture: ComponentFixture<ActivityLog>;
  let element: HTMLElement;

  beforeEach(() => vi.resetAllMocks());

  function page(items: ActivityEntry[], overrides: Partial<PagedResult<ActivityEntry>> = {}): PagedResult<ActivityEntry> {
    return { items, page: 1, pageSize: 20, totalCount: items.length, totalPages: items.length ? 1 : 0, ...overrides };
  }

  async function render(): Promise<void> {
    TestBed.configureTestingModule({ providers: [{ provide: ActivityApi, useValue: api }] });
    fixture = TestBed.createComponent(ActivityLog);
    element = fixture.nativeElement;
    await fixture.whenStable();
  }

  function items(): string[] {
    return Array.from(element.querySelectorAll('.activity-item__text')).map((node) =>
      node.textContent!.replace(/\s+/g, ' ').trim(),
    );
  }

  function button(label: string): HTMLButtonElement {
    return Array.from(element.querySelectorAll('button')).find((candidate) =>
      candidate.textContent!.trim().startsWith(label),
    )!;
  }

  async function choose(index: number, value: string): Promise<void> {
    const select = element.querySelectorAll('select')[index];
    select.value = value;
    select.dispatchEvent(new Event('change'));
    await fixture.whenStable();
  }

  it('loads the first page without filters', async () => {
    api.list.mockReturnValue(of(page([])));

    await render();

    expect(api.list).toHaveBeenCalledWith({ page: 1, pageSize: 20, action: null, entityType: null });
  });

  it('shows each entry as a sentence, with what changed and when', async () => {
    api.list.mockReturnValue(
      of(
        page([
          buildActivity({ id: 'a', action: 'Updated', changes: 'title, status' }),
          buildActivity({ id: 'b', action: 'SignedIn', entityType: 'User', summary: 'jane@example.com' }),
        ]),
      ),
    );

    await render();

    expect(items()).toEqual(['jane@example.com updated task Write report', 'jane@example.com signed in']);
    expect(element.querySelector('.activity-item__changes')?.textContent).toBe('Changed: title, status');
    expect(element.querySelector('time')?.getAttribute('datetime')).toBe('2026-01-15T10:00:00Z');
    expect(element.querySelector('.activity-icon')?.getAttribute('data-action')).toBe('Updated');
    expect(element.textContent).toContain('2 entries');
  });

  it('shows a spinner until the first page arrives', async () => {
    api.list.mockReturnValue(new Subject());

    await render();

    expect(element.querySelector('[role="status"]')?.textContent).toContain('Loading activity');
  });

  it('says so when there is no activity yet', async () => {
    api.list.mockReturnValue(of(page([])));

    await render();

    expect(element.textContent).toContain('No activity yet');
  });

  it('filters by action and by record type, starting again from the first page', async () => {
    api.list.mockReturnValue(of(page([buildActivity()], { page: 3, totalPages: 5, totalCount: 90 })));
    await render();

    await choose(0, 'Deleted');
    expect(api.list).toHaveBeenLastCalledWith({ page: 1, pageSize: 20, action: 'Deleted', entityType: null });

    await choose(1, 'User');
    expect(api.list).toHaveBeenLastCalledWith({ page: 1, pageSize: 20, action: 'Deleted', entityType: 'User' });
  });

  it('offers to clear filters that match nothing', async () => {
    api.list.mockReturnValue(of(page([])));
    await render();
    await choose(0, 'Deleted');
    expect(element.textContent).toContain('Nothing matches these filters');

    button('Clear filters').click();
    await fixture.whenStable();

    expect(api.list).toHaveBeenLastCalledWith({ page: 1, pageSize: 20, action: null, entityType: null });
    expect(element.querySelectorAll('select')[0].value).toBe('');
  });

  it('pages through older and newer entries', async () => {
    api.list.mockReturnValue(of(page([buildActivity()], { page: 1, totalPages: 3, totalCount: 55 })));
    await render();
    expect(element.querySelector('.pager')?.textContent).toContain('Page 1 of 3');
    expect(button('Newer').disabled).toBe(true);

    api.list.mockReturnValue(of(page([buildActivity()], { page: 2, totalPages: 3, totalCount: 55 })));
    button('Older').click();
    await fixture.whenStable();

    expect(api.list).toHaveBeenLastCalledWith(expect.objectContaining({ page: 2 }));
    expect(element.querySelector('.pager')?.textContent).toContain('Page 2 of 3');
    expect(button('Newer').disabled).toBe(false);
  });

  it('has no pager when everything fits on one page', async () => {
    api.list.mockReturnValue(of(page([buildActivity()])));

    await render();

    expect(element.querySelector('.pager')).toBeNull();
  });

  it('refreshes the page it is on', async () => {
    api.list.mockReturnValue(of(page([buildActivity()], { page: 2, totalPages: 3, totalCount: 55 })));
    await render();

    button('Refresh').click();
    await fixture.whenStable();

    expect(api.list).toHaveBeenLastCalledWith(expect.objectContaining({ page: 2 }));
  });

  it('shows an error with a retry when the log cannot be loaded', async () => {
    api.list.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 0 })));
    await render();
    expect(element.querySelector('[role="alert"]')?.textContent).toContain("We couldn't load the activity log");

    api.list.mockReturnValue(of(page([buildActivity()])));
    button('Try again').click();
    await fixture.whenStable();

    expect(items().length).toBe(1);
  });

  it('ignores a slow answer that was overtaken by a newer request', async () => {
    const slow = new Subject<PagedResult<ActivityEntry>>();
    api.list.mockReturnValueOnce(slow);
    await render();

    api.list.mockReturnValue(of(page([buildActivity({ summary: 'Newest request' })])));
    await choose(0, 'Created');
    slow.next(page([buildActivity({ summary: 'Stale answer' })]));
    slow.complete();
    await fixture.whenStable();

    expect(items()).toEqual(['jane@example.com created task Newest request']);
  });
});
