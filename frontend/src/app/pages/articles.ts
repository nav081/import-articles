import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Api } from '../core/api';
import { Article, Category, ListResponse } from '../core/models';

@Component({
  selector: 'app-articles',
  imports: [FormsModule, RouterLink],
  template: `
    <h1>Articles</h1>

    <form class="row" (ngSubmit)="search()">
      <select [(ngModel)]="category" name="category" style="max-width: 240px" (ngModelChange)="search()">
        <option value="">All categories</option>
        @for (c of categories(); track c.id) {
          <option [value]="c.slug">{{ c.name }}</option>
        }
      </select>
      <input [(ngModel)]="q" name="q" placeholder="Search articles" style="max-width: 320px" />
      <button class="btn" type="submit">Search</button>
    </form>

    <div class="grid" style="margin-top: 1.5rem">
      @for (a of items(); track a.id) {
        <a class="card" [routerLink]="['/articles', a.slug]">
          <span class="badge">{{ a.categoryName }}</span>
          <h3>{{ a.title }}</h3>
          <p class="muted">{{ a.summary }}</p>
        </a>
      } @empty {
        <p class="muted">No articles match your search.</p>
      }
    </div>

    @if (total() > pageSize) {
      <div class="row" style="margin-top: 1.5rem; justify-content: center">
        <button class="btn btn-ghost" [disabled]="page() <= 1" (click)="go(page() - 1)">Previous</button>
        <span class="muted">Page {{ page() }} of {{ totalPages() }}</span>
        <button class="btn btn-ghost" [disabled]="page() >= totalPages()" (click)="go(page() + 1)">Next</button>
      </div>
    }
  `,
})
export class Articles {
  private readonly api = inject(Api);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  readonly pageSize = 12;
  readonly items = signal<Article[]>([]);
  readonly total = signal(0);
  readonly page = signal(1);
  readonly categories = signal<Category[]>([]);

  category = '';
  q = '';

  constructor() {
    this.api.get<Category[]>('categories').subscribe((c) => this.categories.set(c));
    this.route.queryParamMap.pipe(takeUntilDestroyed()).subscribe((params) => {
      this.category = params.get('category') ?? '';
      this.q = params.get('q') ?? '';
      this.page.set(Number(params.get('page') ?? 1) || 1);
      this.load();
    });
  }

  totalPages(): number {
    return Math.max(1, Math.ceil(this.total() / this.pageSize));
  }

  search(): void {
    this.navigate({ category: this.category, q: this.q, page: 1 });
  }

  go(page: number): void {
    this.navigate({ category: this.category, q: this.q, page });
  }

  private navigate(queryParams: Record<string, string | number>): void {
    this.router.navigate([], { relativeTo: this.route, queryParams });
  }

  private load(): void {
    this.api
      .get<ListResponse<Article>>('articles', {
        category: this.category,
        q: this.q,
        page: this.page(),
        pageSize: this.pageSize,
      })
      .subscribe((r) => {
        this.items.set(r.items);
        this.total.set(r.total);
      });
  }
}
