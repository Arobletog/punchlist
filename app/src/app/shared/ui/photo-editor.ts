import { ChangeDetectionStrategy, Component, input, output, signal } from '@angular/core';
import { PHOTO_ACCEPTED_TYPES, photoProblem } from '../../core/users/photo';
import { Avatar } from './avatar';

/**
 * Shows a profile photo with the controls to replace or remove it. It only validates the chosen file
 * and emits intentions; the owner uploads it and reports progress back through `busy`.
 */
@Component({
  selector: 'app-photo-editor',
  imports: [Avatar],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="photo-editor">
      <app-avatar [name]="name()" [photoUrl]="photoUrl()" size="xl" />

      <div class="min-w-0">
        <div class="d-flex flex-wrap gap-2">
          <button
            type="button"
            class="btn btn-outline-primary btn-sm"
            [disabled]="busy()"
            (click)="picker.click()"
          >
            @if (busy()) {
              <span class="spinner-border spinner-border-sm me-1" aria-hidden="true"></span>
            } @else {
              <i class="bi bi-camera me-1" aria-hidden="true"></i>
            }
            {{ photoUrl() ? 'Change photo' : 'Upload photo' }}
          </button>

          @if (photoUrl()) {
            <button
              type="button"
              class="btn btn-light btn-sm"
              [disabled]="busy()"
              (click)="removed.emit()"
            >
              Remove
            </button>
          }
        </div>

        @if (problem(); as message) {
          <div class="text-danger small mt-2" role="alert">{{ message }}</div>
        } @else {
          <div class="form-text">JPEG, PNG or WebP, up to 2 MB.</div>
        }
      </div>

      <input
        #picker
        type="file"
        name="photo"
        class="visually-hidden"
        tabindex="-1"
        aria-label="Choose a photo"
        [accept]="accept"
        (change)="choose(picker)"
      />
    </div>
  `,
})
export class PhotoEditor {
  readonly name = input.required<string>();
  readonly photoUrl = input<string | null>(null);
  readonly busy = input(false);

  readonly selected = output<File>();
  readonly removed = output<void>();

  protected readonly accept = PHOTO_ACCEPTED_TYPES.join(',');
  protected readonly problem = signal<string | null>(null);

  protected choose(picker: HTMLInputElement): void {
    const file = picker.files?.[0];

    // Cleared so choosing the same file again (after an error, say) still fires a change event.
    picker.value = '';

    if (!file) {
      return;
    }

    const problem = photoProblem(file);
    this.problem.set(problem);

    if (!problem) {
      this.selected.emit(file);
    }
  }
}
