import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Avatar } from './avatar';

describe('Avatar', () => {
  let fixture: ComponentFixture<Avatar>;
  let element: HTMLElement;

  async function render(inputs: Record<string, unknown>): Promise<void> {
    fixture = TestBed.createComponent(Avatar);
    element = fixture.nativeElement;

    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }

    await fixture.whenStable();
  }

  it('shows up to two initials when there is no photo', async () => {
    await render({ name: '  jane   van der doe ' });

    expect(element.textContent?.trim()).toBe('JV');
    expect(element.querySelector('img')).toBeNull();
  });

  it('shows the photo when there is one', async () => {
    await render({ name: 'Jane Doe', photoUrl: 'https://cdn.example.com/jane.png' });

    expect(element.querySelector('img')?.getAttribute('src')).toBe(
      'https://cdn.example.com/jane.png',
    );
    expect(element.textContent?.trim()).toBe('');
  });

  it('falls back to the initials when the photo fails to load', async () => {
    await render({ name: 'Jane Doe', photoUrl: 'https://cdn.example.com/missing.png' });

    element.querySelector('img')!.dispatchEvent(new Event('error'));
    await fixture.whenStable();

    expect(element.querySelector('img')).toBeNull();
    expect(element.textContent?.trim()).toBe('JD');
  });

  it('tries again when the photo changes after a failure', async () => {
    await render({ name: 'Jane Doe', photoUrl: 'https://cdn.example.com/missing.png' });
    element.querySelector('img')!.dispatchEvent(new Event('error'));
    await fixture.whenStable();

    fixture.componentRef.setInput('photoUrl', 'https://cdn.example.com/new.png');
    await fixture.whenStable();

    expect(element.querySelector('img')?.getAttribute('src')).toBe(
      'https://cdn.example.com/new.png',
    );
  });

  it('is announced by name, unless the name is already next to it', async () => {
    await render({ name: 'Jane Doe' });
    expect(element.getAttribute('role')).toBe('img');
    expect(element.getAttribute('aria-label')).toBe('Jane Doe');

    fixture.componentRef.setInput('decorative', true);
    await fixture.whenStable();
    expect(element.getAttribute('aria-hidden')).toBe('true');
    expect(element.getAttribute('aria-label')).toBeNull();
  });

  it('applies the requested size', async () => {
    await render({ name: 'Jane Doe', size: 'xl' });

    expect(element.classList.contains('avatar')).toBe(true);
    expect(element.classList.contains('avatar--xl')).toBe(true);
  });
});
