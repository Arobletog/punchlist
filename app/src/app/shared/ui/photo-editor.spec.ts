import { ComponentFixture, TestBed } from '@angular/core/testing';
import { PHOTO_MAX_BYTES } from '../../core/users/photo';
import { PhotoEditor } from './photo-editor';

describe('PhotoEditor', () => {
  let fixture: ComponentFixture<PhotoEditor>;
  let element: HTMLElement;
  let selected: File[];
  let removed: number;

  async function render(photoUrl: string | null = null): Promise<void> {
    fixture = TestBed.createComponent(PhotoEditor);
    element = fixture.nativeElement;
    fixture.componentRef.setInput('name', 'Jane Doe');
    fixture.componentRef.setInput('photoUrl', photoUrl);

    selected = [];
    removed = 0;
    fixture.componentInstance.selected.subscribe((file) => selected.push(file));
    fixture.componentInstance.removed.subscribe(() => removed++);

    await fixture.whenStable();
  }

  /** Simulates the user picking a file in the browser's file dialog. */
  async function choose(file: File): Promise<void> {
    const picker = element.querySelector<HTMLInputElement>('input[type="file"]')!;
    Object.defineProperty(picker, 'files', { value: [file], configurable: true });
    picker.dispatchEvent(new Event('change'));
    await fixture.whenStable();
  }

  function file(type: string, size = 1024): File {
    return new File([new Uint8Array(size)], 'photo', { type });
  }

  function buttons(): string[] {
    return Array.from(element.querySelectorAll('button')).map((button) =>
      button.textContent!.trim(),
    );
  }

  it('offers to upload a photo when there is none', async () => {
    await render();

    expect(buttons()).toEqual(['Upload photo']);
  });

  it('offers to change or remove an existing photo', async () => {
    await render('https://cdn.example.com/jane.png');

    expect(buttons()).toEqual(['Change photo', 'Remove']);
  });

  it('only lets the browser pick supported image types', async () => {
    await render();

    expect(element.querySelector('input[type="file"]')?.getAttribute('accept')).toBe(
      'image/jpeg,image/png,image/webp',
    );
  });

  it('emits a valid image', async () => {
    await render();
    const photo = file('image/png');

    await choose(photo);

    expect(selected).toEqual([photo]);
    expect(element.querySelector('[role="alert"]')).toBeNull();
  });

  it('rejects a file that is not a supported image, without emitting it', async () => {
    await render();

    await choose(file('application/pdf'));

    expect(selected).toEqual([]);
    expect(element.querySelector('[role="alert"]')?.textContent).toContain('JPEG, PNG or WebP');
  });

  it('rejects an image over 2 MB, without emitting it', async () => {
    await render();

    await choose(file('image/jpeg', PHOTO_MAX_BYTES + 1));

    expect(selected).toEqual([]);
    expect(element.querySelector('[role="alert"]')?.textContent).toContain('2 MB');
  });

  it('clears the error once a valid image is chosen', async () => {
    await render();
    await choose(file('application/pdf'));

    await choose(file('image/webp'));

    expect(element.querySelector('[role="alert"]')).toBeNull();
    expect(selected.length).toBe(1);
  });

  it('emits the request to remove the photo', async () => {
    await render('https://cdn.example.com/jane.png');

    element.querySelectorAll('button')[1].click();

    expect(removed).toBe(1);
  });

  it('disables its buttons while the owner is busy', async () => {
    await render('https://cdn.example.com/jane.png');

    fixture.componentRef.setInput('busy', true);
    await fixture.whenStable();

    expect(Array.from(element.querySelectorAll('button')).every((button) => button.disabled)).toBe(
      true,
    );
  });
});
