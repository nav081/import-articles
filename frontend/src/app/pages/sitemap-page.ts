import { Component, OnInit, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Api, errorMessage } from '../core/api';
import { Sitemap } from '../core/models';

@Component({
  selector: 'app-sitemap-page',
  imports: [RouterLink],
  template: `
    <h1>Sitemap</h1>

    @if (error()) {
      <div class="alert alert-error">{{ error() }}</div>
    }

    @if (map(); as m) {
      <section>
        <h2>Pages</h2>
        <ul>@for (e of m.pages; track e.path) { <li><a [routerLink]="e.path">{{ e.path }}</a></li> }</ul>
      </section>
      <section>
        <h2>Products &amp; articles</h2>
        <ul>@for (e of m.articles; track e.path) { <li><a [routerLink]="e.path">{{ e.path }}</a></li> }</ul>
      </section>
      <p class="muted small"><a href="/sitemap.xml">View XML sitemap</a></p>
    }
  `,
})
export class SitemapPage implements OnInit {
  private readonly api = inject(Api);

  readonly map = signal<Sitemap | null>(null);
  readonly error = signal('');

  ngOnInit(): void {
    this.api.get<Sitemap>('site/sitemap').subscribe({
      next: (m) => this.map.set(m),
      error: (err) => this.error.set(errorMessage(err, 'Could not load the sitemap.')),
    });
  }
}
