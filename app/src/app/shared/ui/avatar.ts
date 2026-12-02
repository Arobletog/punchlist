import {
  ChangeDetectionStrategy,
  Component,
  booleanAttribute,
  computed,
  effect,
  input,
  signal,
} from '@angular/core';

export type AvatarSize = 'sm' | 'md' | 'lg' | 'xl';

/** A person's photo, or their initials when they have none (or it fails to load). */
@Component({
  selector: 'app-avatar',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    class: 'avatar',
    '[class]': '"avatar--" + size()',
    '[attr.role]': 'decorative() ? null : "img"',
    '[attr.aria-label]': 'decorative() ? null : name()',
    '[attr.aria-hidden]': 'decorative() ? "true" : null',
  },
  template: `
    @if (visiblePhoto(); as url) {
      <img [src]="url" alt="" (error)="failedUrl.set(url)" />
    } @else {
      <span aria-hidden="true">{{ initials() }}</span>
    }
  `,
})
export class Avatar {
  readonly name = input.required<string>();
  readonly photoUrl = input<string | null>(null);
  readonly size = input<AvatarSize>('md');

  /** True when the name is already shown next to the avatar, so screen readers can skip it. */
  readonly decorative = input(false, { transform: booleanAttribute });

  protected readonly failedUrl = signal<string | null>(null);

  protected readonly visiblePhoto = computed(() => {
    const url = this.photoUrl();

    return url && url !== this.failedUrl() ? url : null;
  });

  protected readonly initials = computed(() =>
    this.name()
      .split(/\s+/)
      .filter(Boolean)
      .slice(0, 2)
      .map((part) => part[0].toUpperCase())
      .join(''),
  );

  constructor() {
    // A new photo gets a new URL, which deserves a fresh attempt.
    effect(() => {
      this.photoUrl();
      this.failedUrl.set(null);
    });
  }
}
