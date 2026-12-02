import { DestroyRef, Directive, ElementRef, afterNextRender, inject, output } from '@angular/core';

/**
 * Opens a native `<dialog>` as a modal as soon as it is rendered. The browser provides the focus
 * trap, the backdrop and Escape handling, so no JavaScript widget library is needed.
 * The host component decides when to remove the dialog; this directive only reports dismissals.
 */
@Directive({
  selector: 'dialog[appModal]',
  host: {
    class: 'app-dialog',
    '(cancel)': 'onCancel($event)',
    '(mousedown)': 'onMouseDown($event)',
    '(click)': 'onClick($event)',
  },
})
export class Modal {
  private readonly dialog = inject<ElementRef<HTMLDialogElement>>(ElementRef).nativeElement;

  /** Emitted when the user presses Escape or clicks the backdrop. */
  readonly dismissed = output<void>();

  private pressStartedOnBackdrop = false;

  constructor() {
    let opener: Element | null = null;

    afterNextRender(() => {
      opener = document.activeElement;
      this.dialog.showModal();
    });

    // The owner removes the dialog instead of closing it, so the browser does not hand the focus
    // back by itself. Without this, a keyboard user would start again from the top of the page.
    inject(DestroyRef).onDestroy(() => {
      if (opener instanceof HTMLElement && opener.isConnected) {
        opener.focus();
      }
    });
  }

  protected onCancel(event: Event): void {
    // Keep the dialog open until the owner removes it, so a pending save is never lost silently.
    event.preventDefault();
    this.dismissed.emit();
  }

  protected onMouseDown(event: MouseEvent): void {
    this.pressStartedOnBackdrop = event.target === this.dialog;
  }

  protected onClick(event: MouseEvent): void {
    // A click whose target is the dialog element itself landed on the backdrop, not on its content.
    // The press must have started there too: selecting text and releasing outside is not a dismissal.
    if (event.target === this.dialog && this.pressStartedOnBackdrop) {
      this.dismissed.emit();
    }

    this.pressStartedOnBackdrop = false;
  }
}
