import { Component, OnDestroy, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { errorMessage } from '../core/api';
import { AuthService } from '../core/auth';

const RESEND_SECONDS = 60;

@Component({
  selector: 'app-reset-password',
  imports: [FormsModule],
  template: `
    <div style="max-width: 400px; margin: 2rem auto">
      <h1>Reset password</h1>
      <p class="muted">Enter the 6-digit code sent to your email, then choose a new password.</p>

      @if (error()) {
        <div class="alert alert-error">{{ error() }}</div>
      }
      @if (success()) {
        <div class="alert alert-ok">
          {{ success() }} <a style="cursor: pointer" (click)="goToLogin()">Log in now</a>
        </div>
      }

      <form (ngSubmit)="submit()">
        <div class="field">
          <label for="email">Email</label>
          <input id="email" name="email" type="email" [(ngModel)]="email" required />
        </div>
        <div class="field">
          <label for="otp">Reset code</label>
          <input id="otp" name="otp" inputmode="numeric" autocomplete="one-time-code" pattern="[0-9]{6}" maxlength="6" [(ngModel)]="otp" required />
        </div>
        <div class="field">
          <label for="newPassword">New password</label>
          <input id="newPassword" name="newPassword" type="password" [(ngModel)]="newPassword" required minlength="8" />
        </div>
        <div class="field">
          <label for="confirm">Confirm new password</label>
          <input id="confirm" name="confirm" type="password" [(ngModel)]="confirm" required minlength="8" />
        </div>
        <button class="btn" type="submit" [disabled]="busy() || !!success()" style="width: 100%">Reset password</button>
      </form>

      <p class="muted" style="margin-top: 1rem">
        Didn't get a code?
        @if (cooldown() > 0) {
          Resend in {{ cooldown() }}s
        } @else {
          <a style="cursor: pointer" (click)="resend()">Send a new code</a>
        }
      </p>
    </div>
  `,
})
export class ResetPassword implements OnDestroy {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  readonly error = signal('');
  readonly success = signal('');
  readonly busy = signal(false);
  readonly cooldown = signal(0);

  email = inject(ActivatedRoute).snapshot.queryParamMap.get('email') ?? '';
  otp = '';
  newPassword = '';
  confirm = '';

  private timer: ReturnType<typeof setInterval> | undefined;

  ngOnDestroy(): void {
    clearInterval(this.timer);
  }

  submit(): void {
    this.error.set('');
    if (this.newPassword !== this.confirm) {
      this.error.set('The two passwords do not match.');
      return;
    }
    this.busy.set(true);
    this.auth.resetPassword(this.email, this.otp.trim(), this.newPassword).subscribe({
      next: (res) => {
        this.success.set(res.message);
        this.busy.set(false);
      },
      error: (err) => {
        this.error.set(errorMessage(err, 'Could not reset your password. Please try again.'));
        this.busy.set(false);
      },
    });
  }

  resend(): void {
    this.error.set('');
    this.auth.forgotPassword(this.email).subscribe({
      next: () => this.startCooldown(),
      error: (err) => this.error.set(errorMessage(err, 'Could not send a new code. Please try again.')),
    });
  }

  goToLogin(): void {
    this.router.navigateByUrl('/login');
  }

  private startCooldown(): void {
    this.cooldown.set(RESEND_SECONDS);
    clearInterval(this.timer);
    this.timer = setInterval(() => {
      this.cooldown.update((s) => s - 1);
      if (this.cooldown() <= 0) clearInterval(this.timer);
    }, 1000);
  }
}
