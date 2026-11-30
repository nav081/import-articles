import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom, tap, catchError, of, Observable } from 'rxjs';
import { Api } from './api';
import { AuthResponse, UserDto } from './models';

const TOKEN_KEY = 'ia_token';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly api = inject(Api);
  private readonly _user = signal<UserDto | null>(null);

  readonly user = this._user.asReadonly();
  readonly isLoggedIn = computed(() => this._user() !== null);

  get token(): string | null {
    return localStorage.getItem(TOKEN_KEY);
  }

  /** Restores the session from a stored token before the first route renders. */
  init(): Promise<void> {
    if (!this.token) return Promise.resolve();
    return firstValueFrom(
      this.api.get<UserDto>('auth/me').pipe(
        tap((user) => this._user.set(user)),
        catchError(() => {
          this.logout();
          return of(null);
        }),
      ),
    ).then(() => undefined);
  }

  has(permission: string): boolean {
    return this._user()?.permissions.includes(permission) ?? false;
  }

  login(email: string, password: string): Observable<AuthResponse> {
    return this.api.post<AuthResponse>('auth/login', { email, password }).pipe(tap((res) => this.store(res)));
  }

  register(email: string, password: string, displayName: string): Observable<AuthResponse> {
    return this.api
      .post<AuthResponse>('auth/register', { email, password, displayName })
      .pipe(tap((res) => this.store(res)));
  }

  logout(): void {
    localStorage.removeItem(TOKEN_KEY);
    this._user.set(null);
  }

  forgotPassword(email: string): Observable<{ message: string }> {
    return this.api.post<{ message: string }>('auth/password/forgot', { email });
  }

  resetPassword(email: string, otp: string, newPassword: string): Observable<{ message: string }> {
    return this.api.post<{ message: string }>('auth/password/reset', { email, otp, newPassword });
  }

  private store(res: AuthResponse): void {
    localStorage.setItem(TOKEN_KEY, res.token);
    this._user.set(res.user);
  }
}
