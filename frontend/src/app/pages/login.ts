import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { errorMessage } from '../core/api';
import { AuthService } from '../core/auth';

@Component({
  selector: 'app-login',
  imports: [FormsModule, RouterLink],
  template: `
    <div style="max-width: 400px; margin: 2rem auto">
      <h1>{{ mode() === 'login' ? 'Log in' : 'Create account' }}</h1>

      @if (error()) {
        <div class="alert alert-error">{{ error() }}</div>
      }

      <form (ngSubmit)="submit()">
        @if (mode() === 'register') {
          <div class="field">
            <label for="name">Display name</label>
            <input id="name" name="name" [(ngModel)]="displayName" required />
          </div>
        }
        <div class="field">
          <label for="email">Email</label>
          <input id="email" name="email" type="email" [(ngModel)]="email" required />
        </div>
        <div class="field">
          <label for="password">Password</label>
          <input id="password" name="password" type="password" [(ngModel)]="password" required minlength="8" />
          @if (mode() === 'login') {
            <a routerLink="/forgot-password" style="font-size: .9rem; align-self: flex-end">Forgot password?</a>
          }
        </div>
        <button class="btn" type="submit" [disabled]="busy()" style="width: 100%">
          {{ mode() === 'login' ? 'Log in' : 'Create account' }}
        </button>
      </form>

      <p class="muted" style="margin-top: 1rem">
        @if (mode() === 'login') {
          New here? <a style="cursor: pointer" (click)="switchMode('register')">Create an account</a>
        } @else {
          Already registered? <a style="cursor: pointer" (click)="switchMode('login')">Log in</a>
        }
      </p>
    </div>
  `,
})
export class Login {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly returnUrl = inject(ActivatedRoute).snapshot.queryParamMap.get('returnUrl') || '/';

  readonly mode = signal<'login' | 'register'>('login');
  readonly error = signal('');
  readonly busy = signal(false);

  email = '';
  password = '';
  displayName = '';

  switchMode(mode: 'login' | 'register'): void {
    this.mode.set(mode);
    this.error.set('');
  }

  submit(): void {
    this.error.set('');
    this.busy.set(true);
    const request =
      this.mode() === 'login'
        ? this.auth.login(this.email, this.password)
        : this.auth.register(this.email, this.password, this.displayName);
    request.subscribe({
      next: () => this.router.navigateByUrl(this.returnUrl),
      error: (err) => {
        this.error.set(errorMessage(err, 'Could not sign you in. Check your details and try again.'));
        this.busy.set(false);
      },
    });
  }
}
