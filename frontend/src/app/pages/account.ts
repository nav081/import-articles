import { Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthService } from '../core/auth';

@Component({
  selector: 'app-account',
  imports: [RouterLink],
  template: `
    <h1>Your account</h1>
    @if (auth.user(); as u) {
      <p class="muted">{{ u.displayName }} · {{ u.email }}</p>
    }

    <div class="account-grid">
      <a class="card account-tile" routerLink="/account/orders">
        <strong>Your orders</strong>
        <span class="muted">Track purchases and see where they ship.</span>
      </a>
      <a class="card account-tile" routerLink="/account/addresses">
        <strong>Your addresses</strong>
        <span class="muted">Add, edit or change the default delivery address.</span>
      </a>
    </div>
  `,
})
export class Account {
  protected readonly auth = inject(AuthService);
}

