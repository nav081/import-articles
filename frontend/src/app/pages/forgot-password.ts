import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { errorMessage } from '../core/api';
import { AuthService } from '../core/auth';

@Component({
  selector: 'app-forgot-password',
  imports: [FormsModule],
  template: `
    <div style="max-width: 400px; margin: 2rem auto">
      <h1>Forgot password</h1>
      <p class="muted">Enter your account email and we will send a 6-digit reset code.</p>

      @if (error()) {
        <div class="alert alert-error">{{ error() }}</div>
      }
      @if (message()) {
        <div class="alert alert-ok">{{ message() }}</div>
      }

      <form (ngSubmit)="send()">
        <div class="field">
          <label for="email">Email</label>
          <input id="email" name="email" type="email" [(ngModel)]="email" required />
        </div>
        <button class="btn" type="submit" [disabled]="busy()" style="width: 100%">Send reset code</button>
      </form>

      <p class="muted" style="margin-top: 1rem">
        Already have a code? <a style="cursor: pointer" (click)="goToReset()">Enter it here</a>
        · <a style="cursor: pointer" (click)="backToLogin()">Back to log in</a>
      </p>
    </div>
  `,
})
export class ForgotPassword {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  readonly error = signal('');
  readonly message = signal('');
  readonly busy = signal(false);

  email = '';

  send(): void {
    this.error.set('');
    this.message.set('');
    this.busy.set(true);
    this.auth.forgotPassword(this.email).subscribe({
      next: (res) => {
        this.message.set(res.message);
        this.busy.set(false);
      },
      error: (err) => {
        this.error.set(errorMessage(err, 'Could not send the reset code. Please try again.'));
        this.busy.set(false);
      },
    });
  }

  goToReset(): void {
    this.router.navigate(['/reset-password'], { queryParams: { email: this.email } });
  }

  backToLogin(): void {
    this.router.navigateByUrl('/login');
  }
}
