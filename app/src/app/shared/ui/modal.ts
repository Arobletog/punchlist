import { Directive, ElementRef, afterNextRender, inject, output } from '@angular/core';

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
    '(click)': 'onClick($event)',
  },
})
export class Modal {
  private readonly dialog = inject<ElementRef<HTMLDialogElement>>(ElementRef).nativeElement;

  /** Emitted when the user presses Escape or clicks the backdrop. */
  readonly dismissed = output<void>();

  constructor() {
    afterNextRender(() => this.dialog.showModal());
  }

  protected onCancel(event: Event): void {
    // Keep the dialog open until the owner removes it, so a pending save is never lost silently.
    event.preventDefault();
    this.dismissed.emit();
  }

  protected onClick(event: MouseEvent): void {
    // A click whose target is the dialog element itself landed on the backdrop, not on its content.
    if (event.target === this.dialog) {
      this.dismissed.emit();
    }
  }
}
