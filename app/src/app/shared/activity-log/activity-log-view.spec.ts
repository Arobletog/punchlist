import { ComponentFixture, TestBed } from '@angular/core/testing';
import { buildActivity } from '../../../testing/fixtures';
import { ActivityLogView } from './activity-log-view';
import {
  ActivityFilter,
  ActivityRecord,
  countryName,
  describeActivity,
  isLocalAddress,
  timeAgo,
} from './activity-log.models';

describe('ActivityLogView', () => {
  let fixture: ComponentFixture<ActivityLogView>;
  let element: HTMLElement;
  let filters: ActivityFilter[];
  let pages: number[];
  let refreshes: number;

  async function render(
    entries: ActivityRecord[] | null,
    inputs: Record<string, unknown> = {},
  ): Promise<void> {
    fixture = TestBed.createComponent(ActivityLogView);
    element = fixture.nativeElement;
    fixture.componentRef.setInput('entries', entries);
    fixture.componentRef.setInput('totalCount', entries?.length ?? 0);
    fixture.componentRef.setInput('entityTypes', ['Task', 'User']);

    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }

    filters = [];
    pages = [];
    refreshes = 0;
    fixture.componentInstance.filterChange.subscribe((filter) => filters.push(filter));
    fixture.componentInstance.pageChange.subscribe((page) => pages.push(page));
    fixture.componentInstance.refresh.subscribe(() => refreshes++);

    await fixture.whenStable();
  }

  function text(selector: string, root: ParentNode = element): string {
    return (root.querySelector(selector)?.textContent ?? '').replace(/\s+/g, ' ').trim();
  }

  function button(label: string): HTMLButtonElement {
    return Array.from(element.querySelectorAll('button')).find((candidate) =>
      candidate.textContent!.trim().startsWith(label),
    )!;
  }

  function details(): Record<string, string> {
    return Object.fromEntries(
      Array.from(element.querySelectorAll('.al-details > div')).map((row) => [
        text('dt', row),
        text('dd', row),
      ]),
    );
  }

  it('shows each record as a sentence with what changed', async () => {
    await render([
      buildActivity({ id: 'a', action: 'Updated', changes: 'title, status' }),
      buildActivity({
        id: 'b',
        action: 'SignedIn',
        entityType: 'User',
        summary: 'jane@example.com',
      }),
    ]);

    const sentences = Array.from(element.querySelectorAll('.al-what__text')).map((node) =>
      node.textContent!.replace(/\s+/g, ' ').trim(),
    );
    expect(sentences).toEqual([
      'jane@example.com updated task Write report',
      'jane@example.com signed in',
    ]);
    expect(text('.al-what__changes')).toBe('Changed: title, status');
    expect(element.querySelector('.al-icon')?.getAttribute('data-action')).toBe('Updated');
    expect(text('.al-count')).toBe('2 entries');
  });

  it('shows where the action came from: country with its flag, and the address', async () => {
    await render([buildActivity({ countryCode: 'CR', ipAddress: '203.0.113.7' })]);

    expect(element.querySelector('.al-where .al-flag')?.getAttribute('src')).toBe('flags/cr.svg');
    expect(text('.al-where__country')).toBe('Costa Rica');
    expect(text('.al-where .al-mono')).toBe('203.0.113.7');
  });

  it('says "Local network" for a private address instead of pretending to know a country', async () => {
    await render([buildActivity({ countryCode: null, ipAddress: '192.168.1.20' })]);

    expect(text('.al-where__country')).toBe('Local network');
    expect(element.querySelector('.al-where .al-flag')).toBeNull();
  });

  it('loads flags from wherever its owner serves them', async () => {
    await render([buildActivity({ countryCode: 'US' })], { flagsUrl: '/assets/flags' });

    expect(element.querySelector('.al-flag')?.getAttribute('src')).toBe('/assets/flags/us.svg');
  });

  it('says the location is unknown for a public address without a country', async () => {
    await render([buildActivity({ countryCode: null, ipAddress: '203.0.113.7' })]);

    expect(text('.al-where__country')).toBe('Unknown location');
  });

  it('shows the browser and operating system with an icon for the kind of device', async () => {
    await render([
      buildActivity({ browser: 'Safari 17', operatingSystem: 'iOS 17', deviceType: 'Mobile' }),
    ]);

    expect(text('.al-client')).toBe('Safari 17 · iOS 17');
    expect(element.querySelector('.al-client .bi')?.classList.contains('bi-phone')).toBe(true);
  });

  it('copes with records that have no client details at all', async () => {
    await render([
      buildActivity({
        ipAddress: null,
        countryCode: null,
        browser: null,
        operatingSystem: null,
        deviceType: null,
        userAgent: null,
      }),
    ]);

    expect(text('.al-where')).toBe('');
    expect(text('.al-client')).toBe('');
    expect(details()['IP address']).toBe('Not recorded');
    expect(details()['Browser']).toBe('Unknown');
    expect(details()['User agent']).toBeUndefined();
  });

  it('shows the time both as "how long ago" and as a machine-readable timestamp', async () => {
    const fiveMinutesAgo = new Date(Date.now() - 5 * 60 * 1000).toISOString();

    await render([buildActivity({ occurredAt: fiveMinutesAgo })]);

    expect(text('.al-when span')).toBe('5 minutes ago');
    expect(element.querySelector('time')?.getAttribute('datetime')).toBe(fiveMinutesAgo);
  });

  it('has every detail of a record in its expandable section', async () => {
    await render([
      buildActivity({
        action: 'Updated',
        changes: 'status',
        ipAddress: '203.0.113.7',
        countryCode: 'US',
        browser: 'Chrome 131',
        operatingSystem: 'Windows 10/11',
        deviceType: 'Desktop',
        userAgent: 'Mozilla/5.0 (Windows NT 10.0; Win64; x64)',
      }),
    ]);

    expect(details()).toMatchObject({
      User: 'jane@example.com',
      Action: 'Updated · Task',
      Record: 'Write report',
      'Fields changed': 'status',
      'IP address': '203.0.113.7',
      Country: 'United States (US)',
      Browser: 'Chrome 131',
      'Operating system': 'Windows 10/11',
      Device: 'Desktop',
      'User agent': 'Mozilla/5.0 (Windows NT 10.0; Win64; x64)',
    });
  });

  it('uses a native disclosure, so the details open with mouse and keyboard without any code', async () => {
    await render([buildActivity()]);

    expect(element.querySelector('details > summary.al-row')).not.toBeNull();
    expect(element.querySelector('details')?.hasAttribute('open')).toBe(false);
  });

  it('shows a spinner while the first page is loading', async () => {
    await render(null);

    expect(text('[role="status"]')).toContain('Loading activity');
  });

  it('says so when there is no activity yet', async () => {
    await render([]);

    expect(element.textContent).toContain('No activity yet');
  });

  it('shows an error with a retry instead of the records', async () => {
    await render([buildActivity()], { error: 'Cannot reach the server.' });

    expect(text('[role="alert"]')).toContain('Cannot reach the server.');
    expect(element.querySelector('.al-list')).toBeNull();

    button('Try again').click();
    expect(refreshes).toBe(1);
  });

  it('asks its owner for a filter change, keeping the other filter', async () => {
    await render([buildActivity()], { filter: { action: null, entityType: 'User' } });

    const action = element.querySelector<HTMLSelectElement>('select[name="action"]')!;
    action.value = 'Deleted';
    action.dispatchEvent(new Event('change'));

    expect(filters).toEqual([{ action: 'Deleted', entityType: 'User' }]);
  });

  it('reflects the current filter in the selects', async () => {
    await render([buildActivity()], { filter: { action: 'SignedIn', entityType: 'User' } });

    expect(element.querySelector<HTMLSelectElement>('select[name="action"]')!.value).toBe(
      'SignedIn',
    );
    expect(element.querySelector<HTMLSelectElement>('select[name="recordType"]')!.value).toBe(
      'User',
    );
  });

  it('hides the record type filter when the owner offers no record types', async () => {
    await render([buildActivity()], { entityTypes: [] });

    expect(element.querySelector('select[name="recordType"]')).toBeNull();
  });

  it('offers to clear filters that match nothing', async () => {
    await render([], { filter: { action: 'Deleted', entityType: null } });
    expect(element.textContent).toContain('Nothing matches these filters');

    button('Clear filters').click();

    expect(filters).toEqual([{ action: null, entityType: null }]);
  });

  it('asks for the next and previous page', async () => {
    await render([buildActivity()], { page: 2, totalPages: 3 });
    expect(text('.al-pager')).toContain('Page 2 of 3');

    button('Older').click();
    button('Newer').click();

    expect(pages).toEqual([3, 1]);
  });

  it('disables the pager at the ends and while loading', async () => {
    await render([buildActivity()], { page: 1, totalPages: 2 });
    expect(button('Newer').disabled).toBe(true);
    expect(button('Older').disabled).toBe(false);

    fixture.componentRef.setInput('loading', true);
    await fixture.whenStable();

    expect(button('Older').disabled).toBe(true);
    expect(element.querySelector('.al-list')?.classList.contains('al-list--loading')).toBe(true);
  });

  it('has no pager when everything fits on one page', async () => {
    await render([buildActivity()]);

    expect(element.querySelector('.al-pager')).toBeNull();
  });

  it('asks for a refresh', async () => {
    await render([buildActivity()]);

    button('Refresh').click();

    expect(refreshes).toBe(1);
  });
});

describe('describeActivity', () => {
  it('says who did what to which record', () => {
    expect(describeActivity(buildActivity({ action: 'Created' }))).toEqual({
      actor: 'jane@example.com',
      verb: 'created task',
      target: 'Write report',
    });
    expect(
      describeActivity(
        buildActivity({ action: 'Deleted', entityType: 'User', summary: 'bob@example.com' }),
      ),
    ).toEqual({
      actor: 'jane@example.com',
      verb: 'deleted user',
      target: 'bob@example.com',
    });
  });

  it('describes a sign-in with the user as the subject', () => {
    const entry = buildActivity({
      action: 'SignedIn',
      entityType: 'User',
      summary: 'jane@example.com',
    });

    expect(describeActivity(entry)).toEqual({
      actor: 'jane@example.com',
      verb: 'signed in',
      target: null,
    });
  });

  it('describes a user created while nobody was signed in as a registration', () => {
    const entry = buildActivity({
      action: 'Created',
      entityType: 'User',
      summary: 'new@example.com',
      actorId: null,
      actorName: null,
    });

    expect(describeActivity(entry)).toEqual({
      actor: 'new@example.com',
      verb: 'registered',
      target: null,
    });
  });

  it('describes someone changing their own account without repeating their address', () => {
    const own = buildActivity({
      action: 'Updated',
      entityType: 'User',
      entityId: 'user-1',
      actorId: 'user-1',
      summary: 'jane@example.com',
    });
    const anonymous = buildActivity({
      action: 'Updated',
      entityType: 'User',
      summary: 'new@example.com',
      actorId: null,
      actorName: null,
    });

    expect(describeActivity(own)).toEqual({
      actor: 'jane@example.com',
      verb: 'updated their account',
      target: null,
    });
    expect(describeActivity(anonymous).actor).toBe('new@example.com');
  });

  it('still names the user when an administrator changes someone else', () => {
    const entry = buildActivity({
      action: 'Updated',
      entityType: 'User',
      entityId: 'user-2',
      actorId: 'user-1',
      summary: 'bob@example.com',
    });

    expect(describeActivity(entry).target).toBe('bob@example.com');
  });

  it('does not invent an actor for other anonymous changes', () => {
    expect(
      describeActivity(buildActivity({ action: 'Created', actorId: null, actorName: null })).actor,
    ).toBe('Someone not signed in');
  });
});

describe('activity log helpers', () => {
  it('names countries from their code, in the requested language', () => {
    expect(countryName('CR')).toBe('Costa Rica');
    expect(countryName('us')).toBe('United States');
    expect(countryName('DE', 'es')).toBe('Alemania');
  });

  it('has no name for a missing or malformed country code', () => {
    expect(countryName(null)).toBeNull();
    expect(countryName('')).toBeNull();
    expect(countryName('USA')).toBeNull();
  });

  it.each([
    '127.0.0.1',
    '::1',
    '10.0.0.5',
    '172.16.4.1',
    '172.31.0.1',
    '192.168.1.20',
    '169.254.1.1',
    'fe80::1',
    'fd00::1',
  ])('treats %s as a local address', (address) => expect(isLocalAddress(address)).toBe(true));

  it.each(['8.8.8.8', '172.32.0.1', '203.0.113.7', '2001:4860:4860::8888', '', null])(
    'does not treat %s as a local address',
    (address) => expect(isLocalAddress(address)).toBe(false),
  );

  it('describes how long ago something happened', () => {
    const now = new Date('2026-06-15T12:00:00Z');

    expect(timeAgo('2026-06-15T11:59:40Z', now)).toBe('just now');
    expect(timeAgo('2026-06-15T11:55:00Z', now)).toBe('5 minutes ago');
    expect(timeAgo('2026-06-15T09:00:00Z', now)).toBe('3 hours ago');
    expect(timeAgo('2026-06-14T12:00:00Z', now)).toBe('yesterday');
    expect(timeAgo('2026-04-15T12:00:00Z', now)).toBe('2 months ago');
    expect(timeAgo('2024-06-15T12:00:00Z', now)).toBe('2 years ago');
  });
});
