import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Logo } from './logo';

/**
 * Frame of the signed-out pages (login, register, confirm email): a brand panel beside the page's
 * own content. Below the `lg` breakpoint the panel is dropped and a compact logo sits above the
 * content instead, so a phone shows the form straight away.
 */
@Component({
  selector: 'app-auth-layout',
  imports: [RouterLink, Logo],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="auth-split">
      <aside class="auth-brand" aria-label="About Punchlist">
        <a class="brand brand--light" routerLink="/login">
          <app-logo />
          Punchlist
        </a>

        <div>
          <p class="auth-brand__eyebrow">The last ten percent</p>
          <p class="auth-brand__title">Nothing's done until it's ticked off.</p>

          <!-- Decorative: what a list looks like, so the page says what the product is without a slogan. -->
          <ul class="punch-sample" aria-hidden="true">
            <li class="punch-sample__item punch-sample__item--done">
              <span class="punch-sample__no">01</span>
              <span class="punch-sample__text">Fix the login redirect</span>
              <i class="bi bi-check-lg"></i>
            </li>
            <li class="punch-sample__item punch-sample__item--done">
              <span class="punch-sample__no">02</span>
              <span class="punch-sample__text">Write the release notes</span>
              <i class="bi bi-check-lg"></i>
            </li>
            <li class="punch-sample__item">
              <span class="punch-sample__no">03</span>
              <span class="punch-sample__text">Walk the client through it</span>
              <span class="punch-sample__due">due Fri</span>
            </li>
          </ul>
        </div>

        <p class="auth-brand__note">Your list is yours. Nobody else can see or change it.</p>
      </aside>

      <main class="auth-panel">
        <div class="auth-panel__content">
          <a class="brand auth-panel__brand" routerLink="/login">
            <app-logo />
            Punchlist
          </a>

          <ng-content />
        </div>
      </main>
    </div>
  `,
})
export class AuthLayout {}
