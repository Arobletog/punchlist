import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { ToastService } from '../../core/notifications/toast-service';

@Component({
  selector: 'app-toast-container',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="toast-container position-fixed bottom-0 end-0 p-3" aria-live="polite">
      @for (toast of toasts.toasts(); track toast.id) {
        <div
          class="toast show align-items-center border-0 text-white"
          [class.bg-success]="toast.kind === 'success'"
          [class.bg-danger]="toast.kind === 'error'"
          [attr.role]="toast.kind === 'error' ? 'alert' : 'status'"
        >
          <div class="d-flex">
            <div class="toast-body">
              <i
                class="bi me-2"
                [class.bi-check-circle-fill]="toast.kind === 'success'"
                [class.bi-exclamation-triangle-fill]="toast.kind === 'error'"
                aria-hidden="true"
              ></i>
              {{ toast.message }}
            </div>
            <button
              type="button"
              class="btn-close btn-close-white me-2 m-auto"
              aria-label="Dismiss"
              (click)="toasts.dismiss(toast.id)"
            ></button>
          </div>
        </div>
      }
    </div>
  `,
})
export class ToastContainer {
  protected readonly toasts = inject(ToastService);
}
