import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from '../core/auth/auth-service';
import { photoUrl } from '../core/users/photo';
import { UsersApi } from '../core/users/users-api';
import { Avatar } from '../shared/ui/avatar';
import { Logo } from '../shared/ui/logo';

interface NavItem {
  path: string;
  label: string;
  icon: string;
}

const WORKSPACE: NavItem[] = [{ path: '/tasks', label: 'Tasks', icon: 'bi-list-check' }];

const ADMINISTRATION: NavItem[] = [
  { path: '/users', label: 'Users', icon: 'bi-people' },
  { path: '/activity', label: 'Activity log', icon: 'bi-clock-history' },
];

const COLLAPSED_KEY = 'taskmanager.sidebarCollapsed';

/**
 * Frame shared by every signed-in page: a side menu plus the routed content.
 * From the `lg` breakpoint up the menu is always visible and can be collapsed to icons; below it,
 * it is a drawer that slides in over the page from a button in the top bar.
 */
@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, Avatar, Logo],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(document:keydown.escape)': 'closeMenu()' },
  templateUrl: './shell.html',
})
export class Shell {
  private readonly router = inject(Router);
  protected readonly auth = inject(AuthService);

  protected readonly workspace = WORKSPACE;
  protected readonly administration = ADMINISTRATION;

  /** The drawer on small screens. */
  protected readonly menuOpen = signal(false);

  /** Icons-only menu on large screens; remembered between visits. */
  protected readonly collapsed = signal(readCollapsed());

  protected readonly photo = computed(() => photoUrl(this.auth.user()));

  constructor() {
    // The session keeps a copy of the user from sign-in time. An administrator may have changed
    // their name, role or photo since, so the copy is refreshed whenever the app is opened.
    // A failure needs no handling here: a rejected session is dealt with by the auth interceptor.
    inject(UsersApi)
      .me()
      .subscribe({ next: (user) => this.auth.updateUser(user), error: () => undefined });
  }

  protected closeMenu(): void {
    this.menuOpen.set(false);
  }

  protected toggleCollapsed(): void {
    const collapsed = !this.collapsed();

    this.collapsed.set(collapsed);

    try {
      localStorage.setItem(COLLAPSED_KEY, String(collapsed));
    } catch {
      // Without storage the choice simply lasts until the page is reloaded.
    }
  }

  protected logout(): void {
    this.auth.logout();
    void this.router.navigate(['/login']);
  }
}

function readCollapsed(): boolean {
  try {
    return localStorage.getItem(COLLAPSED_KEY) === 'true';
  } catch {
    return false;
  }
}
