import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  inject,
  input,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../../core/auth/auth-service';
import { toApiError } from '../../../core/http/api-error';
import { photoUrl } from '../../../core/users/photo';
import { controlError } from '../../../shared/forms/control-error';
import { AuthLayout } from '../../../shared/ui/auth-layout';
import { Avatar } from '../../../shared/ui/avatar';

const DEMO_CREDENTIALS = { email: 'demo@taskmanager.dev', password: 'Demo123!' };
const EMAIL_NOT_CONFIRMED = 'auth.email_not_confirmed';

type Step = 'email' | 'password';

/**
 * Sign-in in two steps: first the email, then the password. Someone who signed in on this browser
 * before is recognised and starts at the second step.
 *
 * The first step does not ask the server anything, so it gives no hint about which addresses have
 * an account. It only decides what the page shows.
 */
@Component({
  selector: 'app-login',
  imports: [ReactiveFormsModule, RouterLink, Avatar, AuthLayout],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './login.html',
})
export class Login {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly injector = inject(Injector);
  private readonly destroyRef = inject(DestroyRef);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;

  /** Bound from the `returnUrl` query parameter set by the auth guard. */
  readonly returnUrl = input<string>();

  protected readonly demo = DEMO_CREDENTIALS;
  protected readonly submitting = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly passwordVisible = signal(false);
  protected readonly controlError = controlError;

  /** The last person who signed in here: greeted by name and photo, with their email filled in. */
  protected readonly remembered = this.auth.rememberedUser;
  protected readonly rememberedPhoto = computed(() => photoUrl(this.remembered()));

  protected readonly step = signal<Step>(this.remembered() ? 'password' : 'email');

  /** Set when the API refuses the login because this address is still waiting for confirmation. */
  protected readonly unconfirmedEmail = signal<string | null>(null);
  protected readonly resendState = signal<'idle' | 'sending' | 'sent'>('idle');

  protected readonly form = inject(FormBuilder).nonNullable.group({
    email: [this.remembered()?.email ?? '', [Validators.required, Validators.email]],
    password: ['', Validators.required],
  });

  /** One form for both steps, so Enter always does "the next thing". */
  protected onSubmit(): void {
    if (this.step() === 'email') {
      this.next();
    } else {
      this.submit();
    }
  }

  protected useDemoAccount(): void {
    this.form.setValue(DEMO_CREDENTIALS);
    this.step.set('password');
    this.submit();
  }

  /** Back to the first step, for a mistyped address or for someone else's account. */
  protected useAnotherAccount(): void {
    this.auth.forgetUser();
    // Explicit values: a bare reset() would restore the remembered email the form started with.
    this.form.reset({ email: '', password: '' });
    this.clearMessages();
    this.goTo('email');
  }

  private next(): void {
    const email = this.form.controls.email;

    if (email.invalid) {
      email.markAsTouched();
      return;
    }

    this.clearMessages();
    this.goTo('password');
  }

  private submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const credentials = this.form.getRawValue();

    this.submitting.set(true);
    this.clearMessages();

    this.auth
      .login(credentials)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => void this.router.navigateByUrl(this.safeReturnUrl()),
        error: (error: unknown) => {
          const apiError = toApiError(error);

          if (apiError.code === EMAIL_NOT_CONFIRMED) {
            this.unconfirmedEmail.set(credentials.email);
          } else {
            this.errorMessage.set(apiError.message);
          }

          this.submitting.set(false);
        },
      });
  }

  protected resendConfirmation(): void {
    const email = this.unconfirmedEmail();

    if (!email || this.resendState() === 'sending') {
      return;
    }

    this.resendState.set('sending');

    this.auth.resendConfirmation(email).subscribe({
      next: () => this.resendState.set('sent'),
      error: (error: unknown) => {
        this.resendState.set('idle');
        this.unconfirmedEmail.set(null);
        this.errorMessage.set(toApiError(error).message);
      },
    });
  }

  /** Shows a step and puts the cursor in its field, so the keyboard flow is never interrupted. */
  private goTo(step: Step): void {
    this.step.set(step);

    afterNextRender(() => this.host.querySelector<HTMLInputElement>(`#${step}`)?.focus(), {
      injector: this.injector,
    });
  }

  private clearMessages(): void {
    this.errorMessage.set(null);
    this.unconfirmedEmail.set(null);
    this.resendState.set('idle');
  }

  /** Only in-app paths are honoured, so a crafted link cannot redirect to another site after login. */
  private safeReturnUrl(): string {
    const url = this.returnUrl();

    return url && url.startsWith('/') && !url.startsWith('//') ? url : '/tasks';
  }
}
