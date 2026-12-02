import { computed, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { NEVER, of, throwError } from 'rxjs';
import { AuthService } from '../core/auth/auth-service';
import { User } from '../core/models/auth.models';
import { UsersApi } from '../core/users/users-api';
import { environment } from '../../environments/environment';
import { buildUser } from '../../testing/fixtures';
import { Shell } from './shell';

describe('Shell', () => {
  const user = signal<User | null>(null);
  const auth = {
    user,
    isAdmin: computed(() => user()?.role === 'Admin'),
    logout: vi.fn(),
    updateUser: vi.fn((updated: User) => user.set(updated)),
  };
  const usersApi = { me: vi.fn() };
  let fixture: ComponentFixture<Shell>;
  let element: HTMLElement;

  beforeEach(() => {
    vi.clearAllMocks();
    localStorage.clear();
    usersApi.me.mockReturnValue(NEVER);
  });

  async function render(current: User): Promise<void> {
    user.set(current);
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: AuthService, useValue: auth },
        { provide: UsersApi, useValue: usersApi },
      ],
    });

    fixture = TestBed.createComponent(Shell);
    element = fixture.nativeElement;
    await fixture.whenStable();
  }

  function navLinks(): string[] {
    return Array.from(element.querySelectorAll('.app-sidebar__nav .app-nav__link')).map((link) =>
      link.textContent!.trim(),
    );
  }

  function sections(): string[] {
    return Array.from(element.querySelectorAll('.app-nav__section')).map((node) =>
      node.textContent!.trim(),
    );
  }

  function toggle(): HTMLButtonElement {
    return element.querySelector<HTMLButtonElement>('.app-topbar__toggle')!;
  }

  function sidebar(): HTMLElement {
    return element.querySelector<HTMLElement>('#main-menu')!;
  }

  function collapseButton(): HTMLButtonElement {
    return element.querySelector<HTMLButtonElement>('.app-sidebar__collapse')!;
  }

  function isCollapsed(): boolean {
    return element.querySelector('.app-frame')!.classList.contains('app-frame--collapsed');
  }

  it('shows regular users their workspace only', async () => {
    await render(buildUser());

    expect(sections()).toEqual(['Workspace']);
    expect(navLinks()).toEqual(['Tasks']);
  });

  it('shows administrators the administration modules', async () => {
    await render(buildUser({ role: 'Admin' }));

    expect(sections()).toEqual(['Workspace', 'Administration']);
    expect(navLinks()).toEqual(['Tasks', 'Users', 'Activity log']);
    expect(element.querySelector('.app-nav__link[href="/users"]')).not.toBeNull();
    expect(element.querySelector('.app-nav__link[href="/activity"]')).not.toBeNull();
  });

  it('shows who is signed in and links to their profile', async () => {
    await render(buildUser({ photoVersion: 'v3' }));

    const account = element.querySelector('.account-link')!;
    expect(account.getAttribute('href')).toBe('/profile');
    expect(account.textContent).toContain('Jane Doe');
    expect(account.textContent).toContain('jane@example.com');
    expect(account.querySelector('img')?.getAttribute('src')).toBe(
      `${environment.apiUrl}/users/user-1/photo?v=v3`,
    );
  });

  it('shows initials for a user without a photo', async () => {
    await render(buildUser());

    expect(element.querySelector('.account-link .avatar')?.textContent?.trim()).toBe('JD');
  });

  describe('drawer on small screens', () => {
    it('is closed at first and opens with the button in the top bar', async () => {
      await render(buildUser());
      expect(sidebar().classList.contains('app-sidebar--open')).toBe(false);
      expect(element.querySelector('.app-sidebar-backdrop')).toBeNull();
      expect(toggle().getAttribute('aria-expanded')).toBe('false');
      expect(toggle().getAttribute('aria-label')).toBe('Open menu');

      toggle().click();
      await fixture.whenStable();

      expect(sidebar().classList.contains('app-sidebar--open')).toBe(true);
      expect(toggle().getAttribute('aria-expanded')).toBe('true');
      expect(toggle().getAttribute('aria-label')).toBe('Close menu');
    });

    it('closes after choosing a destination', async () => {
      await render(buildUser());
      vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
      toggle().click();
      await fixture.whenStable();

      element.querySelector<HTMLElement>('.app-nav__link')!.click();
      await fixture.whenStable();

      expect(sidebar().classList.contains('app-sidebar--open')).toBe(false);
    });

    it('closes when the page behind it is clicked', async () => {
      await render(buildUser());
      toggle().click();
      await fixture.whenStable();

      element.querySelector<HTMLElement>('.app-sidebar-backdrop')!.click();
      await fixture.whenStable();

      expect(sidebar().classList.contains('app-sidebar--open')).toBe(false);
      expect(element.querySelector('.app-sidebar-backdrop')).toBeNull();
    });

    it('closes with the Escape key', async () => {
      await render(buildUser());
      toggle().click();
      await fixture.whenStable();

      document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
      await fixture.whenStable();

      expect(sidebar().classList.contains('app-sidebar--open')).toBe(false);
    });
  });

  describe('collapsing to icons on large screens', () => {
    it('starts expanded and collapses on request', async () => {
      await render(buildUser());
      expect(isCollapsed()).toBe(false);
      expect(collapseButton().getAttribute('aria-label')).toBe('Collapse menu');

      collapseButton().click();
      await fixture.whenStable();

      expect(isCollapsed()).toBe(true);
      expect(collapseButton().getAttribute('aria-label')).toBe('Expand menu');
      expect(collapseButton().getAttribute('aria-pressed')).toBe('true');
    });

    it('keeps the labels for screen readers and adds tooltips when collapsed', async () => {
      await render(buildUser());

      collapseButton().click();
      await fixture.whenStable();

      const link = element.querySelector('.app-nav__link')!;
      expect(link.textContent).toContain('Tasks');
      expect(link.getAttribute('title')).toBe('Tasks');
    });

    it('remembers the choice for the next visit', async () => {
      await render(buildUser());
      collapseButton().click();
      await fixture.whenStable();

      TestBed.resetTestingModule();
      await render(buildUser());

      expect(isCollapsed()).toBe(true);
    });
  });

  it('refreshes the signed-in user when the app opens, so a role change shows without signing in again', async () => {
    usersApi.me.mockReturnValue(of(buildUser({ role: 'Admin', fullName: 'Jane Promoted' })));

    await render(buildUser());

    expect(auth.updateUser).toHaveBeenCalledWith(expect.objectContaining({ role: 'Admin' }));
    expect(navLinks()).toEqual(['Tasks', 'Users', 'Activity log']);
    expect(element.querySelector('.account-link')?.textContent).toContain('Jane Promoted');
  });

  it('keeps working with what it has when that refresh fails', async () => {
    usersApi.me.mockReturnValue(throwError(() => new Error('offline')));

    await render(buildUser());

    expect(navLinks()).toEqual(['Tasks']);
  });

  it('signs out and returns to the login page', async () => {
    await render(buildUser());
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    const signOut = Array.from(element.querySelectorAll('button')).find((button) =>
      button.textContent!.includes('Sign out'),
    )!;
    signOut.click();

    expect(auth.logout).toHaveBeenCalled();
    expect(navigate).toHaveBeenCalledWith(['/login']);
  });
});
