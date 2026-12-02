import { ChangeDetectionStrategy, Component, OnInit, inject, input, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../../core/auth/auth-service';
import { describeApiError } from '../../../core/http/api-error';
import { controlError } from '../../../shared/forms/control-error';
import { AuthLayout } from '../../../shared/ui/auth-layout';

type State = 'confirming' | 'confirmed' | 'failed';

/** Landing page of the link in the confirmation email: `/confirm-email?userId=…&token=…`. */
@Component({
  selector: 'app-confirm-email',
  imports: [ReactiveFormsModule, RouterLink, AuthLayout],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './confirm-email.html',
})
export class ConfirmEmail implements OnInit {
  private readonly auth = inject(AuthService);

  /** Bound from the query parameters of the emailed link. */
  readonly userId = input<string>();
  readonly token = input<string>();

  protected readonly state = signal<State>('confirming');
  protected readonly failure = signal('');
  protected readonly resendState = signal<'idle' | 'sending' | 'sent'>('idle');
  protected readonly controlError = controlError;
  protected readonly isSignedIn = this.auth.isAuthenticated;

  protected readonly resendForm = inject(FormBuilder).nonNullable.group({
    email: ['', [Validators.required, Validators.email]],
  });

  ngOnInit(): void {
    const userId = this.userId();
    const token = this.token();

    if (!userId || !token) {
      this.fail('This confirmation link is incomplete. Open the link from the email again.');
      return;
    }

    this.auth.confirmEmail(userId, token).subscribe({
      next: () => this.state.set('confirmed'),
      error: (error: unknown) => this.fail(describeApiError(error)),
    });
  }

  protected resend(): void {
    if (this.resendForm.invalid) {
      this.resendForm.markAllAsTouched();
      return;
    }

    this.resendState.set('sending');

    this.auth.resendConfirmation(this.resendForm.getRawValue().email).subscribe({
      next: () => this.resendState.set('sent'),
      error: (error: unknown) => {
        this.resendState.set('idle');
        this.failure.set(describeApiError(error));
      },
    });
  }

  private fail(message: string): void {
    this.failure.set(message);
    this.state.set('failed');
  }
}
