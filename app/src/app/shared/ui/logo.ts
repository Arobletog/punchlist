import { ChangeDetectionStrategy, Component } from '@angular/core';

/**
 * The Punchlist mark: a box with a tick that overshoots it, the way an item gets struck off a
 * printed list by hand. The box takes the surrounding text colour; the tick is always the accent.
 */
@Component({
  selector: 'app-logo',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'logo' },
  template: `
    <svg viewBox="0 0 32 32" fill="none" aria-hidden="true" focusable="false">
      <rect x="4" y="9" width="18" height="18" rx="2.5" stroke="currentColor" stroke-width="2.5" />
      <path
        class="logo__tick"
        d="M9.5 17.5l4.6 5.1L28 5.5"
        stroke-width="3.6"
        stroke-linecap="round"
        stroke-linejoin="round"
      />
    </svg>
  `,
})
export class Logo {}
