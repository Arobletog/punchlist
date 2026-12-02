import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AuthLayout } from './auth-layout';

@Component({
  imports: [AuthLayout],
  template: `<app-auth-layout><h1>Sign in</h1></app-auth-layout>`,
})
class Host {}

describe('AuthLayout', () => {
  let element: HTMLElement;

  beforeEach(async () => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    const fixture = TestBed.createComponent(Host);
    element = fixture.nativeElement;
    await fixture.whenStable();
  });

  it('shows the page content in the main area, beside the brand panel', () => {
    expect(element.querySelector('main h1')?.textContent).toBe('Sign in');
    expect(element.querySelector('aside.auth-brand')?.textContent).toContain(
      "Nothing's done until it's ticked off.",
    );
  });

  it('keeps the page heading as the only h1', () => {
    expect(element.querySelectorAll('h1').length).toBe(1);
  });

  it('has a logo in the content area for screens where the brand panel is hidden', () => {
    const logo = element.querySelector('main .auth-panel__brand');

    expect(logo?.textContent).toContain('Punchlist');
    expect(logo?.querySelector('svg')).not.toBeNull();
    expect(logo?.getAttribute('href')).toBe('/login');
  });
});
