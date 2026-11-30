import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';

@Component({
  selector: 'app-not-found',
  imports: [RouterLink],
  template: `
    <div style="max-width: 560px; margin: 3rem auto; text-align: center">
      <p class="muted" style="font-size: 3rem; margin: 0">404</p>
      <h1>Page not found</h1>
      <p class="muted">The page you were looking for has moved or does not exist.</p>
      <p class="row" style="justify-content: center">
        <a routerLink="/" class="btn">Back to home</a>
      </p>
    </div>
  `,
})
export class NotFound {}
