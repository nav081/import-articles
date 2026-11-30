import { Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Location } from '@angular/common';

@Component({
  selector: 'app-error-page',
  imports: [RouterLink],
  template: `
    <div style="max-width: 560px; margin: 3rem auto; text-align: center">
      <p class="muted" style="font-size: 3rem; margin: 0">Oops</p>
      <h1>Something went wrong</h1>
      <p class="muted">We hit an unexpected problem. Please try again in a moment. Nothing you entered has been lost.</p>
      <p class="row" style="justify-content: center">
        <button class="btn" type="button" (click)="retry()">Try again</button>
        <a routerLink="/">Back to home</a>
        <a routerLink="/status">Check system status</a>
      </p>
    </div>
  `,
})
export class ErrorPage {
  private readonly location = inject(Location);

  retry(): void {
    this.location.back();
  }
}
