import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Modal } from './modal';

@Component({
  imports: [Modal],
  template: `
    <button id="opener" type="button" (click)="open.set(true)">Open</button>
    @if (open()) {
      <dialog appModal (dismissed)="dismissals.update((count) => count + 1)">
        <input id="inside" />
      </dialog>
    }
  `,
})
class Host {
  readonly open = signal(false);
  readonly dismissals = signal(0);
}

describe('Modal', () => {
  let fixture: ComponentFixture<Host>;
  let element: HTMLElement;

  beforeAll(() => {
    // The test DOM has no top layer; opening is all these tests need from it.
    HTMLDialogElement.prototype.showModal ??= function (this: HTMLDialogElement) {
      this.setAttribute('open', '');
    };
  });

  beforeEach(async () => {
    fixture = TestBed.createComponent(Host);
    element = fixture.nativeElement;
    document.body.appendChild(element);
    await fixture.whenStable();
  });

  afterEach(() => element.remove());

  async function openDialog(): Promise<HTMLDialogElement> {
    const opener = element.querySelector<HTMLButtonElement>('#opener')!;
    opener.focus();
    opener.click();
    await fixture.whenStable();

    return element.querySelector('dialog')!;
  }

  function mouse(type: 'mousedown' | 'click', target: Element): void {
    target.dispatchEvent(new MouseEvent(type, { bubbles: true }));
  }

  it('reports a click on the backdrop as a dismissal', async () => {
    const dialog = await openDialog();

    mouse('mousedown', dialog);
    mouse('click', dialog);

    expect(fixture.componentInstance.dismissals()).toBe(1);
  });

  it('does not dismiss when a text selection that started inside ends on the backdrop', async () => {
    const dialog = await openDialog();

    mouse('mousedown', dialog.querySelector('#inside')!);
    mouse('click', dialog);

    expect(fixture.componentInstance.dismissals()).toBe(0);
  });

  it('reports Escape as a dismissal and leaves closing to the owner', async () => {
    const dialog = await openDialog();
    const cancel = new Event('cancel', { cancelable: true });

    dialog.dispatchEvent(cancel);

    expect(cancel.defaultPrevented).toBe(true);
    expect(fixture.componentInstance.dismissals()).toBe(1);
  });

  it('gives the focus back to whatever opened it', async () => {
    await openDialog();
    element.querySelector<HTMLInputElement>('#inside')!.focus();

    fixture.componentInstance.open.set(false);
    await fixture.whenStable();

    expect(document.activeElement).toBe(element.querySelector('#opener'));
  });
});
