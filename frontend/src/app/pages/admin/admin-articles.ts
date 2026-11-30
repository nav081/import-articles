import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { Api, errorMessage } from '../../core/api';
import { AuthService } from '../../core/auth';
import { Article, Perm } from '../../core/models';

@Component({
  selector: 'app-admin-articles',
  imports: [RouterLink, DatePipe],
  template: `
    <div class="page-head">
      <h1>Articles</h1>
      <a routerLink="/admin/articles/new" class="btn">New item</a>
    </div>

    @if (message()) {
      <div class="alert" [class.alert-error]="isError()" [class.alert-ok]="!isError()">{{ message() }}</div>
    }

    <div class="toolbar">
      <input class="search-input" placeholder="Search title or category" [value]="query()" (input)="query.set($any($event.target).value)" />
      <select style="width: auto" [value]="statusFilter()" (change)="statusFilter.set($any($event.target).value)">
        <option value="">All statuses</option>
        <option value="Draft">Draft</option>
        <option value="InReview">In review</option>
        <option value="Published">Published</option>
      </select>
      <span class="muted small">{{ filtered().length }} of {{ articles().length }}</span>
    </div>

    <div class="table-wrap">
      <table>
        <thead>
          <tr><th>Title</th><th>Type</th><th>Category</th><th>Author</th><th>Status</th><th>Updated</th><th></th></tr>
        </thead>
        <tbody>
          @for (a of filtered(); track a.id) {
            <tr>
              <td><strong>{{ a.title }}</strong></td>
              <td>{{ a.priceTiers.length ? 'Product' : 'Article' }}</td>
              <td>{{ a.categoryName }}</td>
              <td>{{ a.authorName }}</td>
              <td>
                <span class="badge" [class.badge-ok]="a.status === 'Published'" [class.badge-warn]="a.status !== 'Published'">
                  {{ a.status }}
                </span>
              </td>
              <td>{{ a.updatedAt | date: 'mediumDate' }}</td>
              <td>
                <div class="row">
                  <a class="btn btn-ghost btn-sm" [routerLink]="['/admin/articles', a.id]">Edit</a>
                  @if (a.status === 'Draft') {
                    <button class="btn btn-ghost btn-sm" (click)="act(a, 'submit')">Submit for review</button>
                  }
                  @if (auth.has(perm.articlesPublish) && a.status !== 'Published') {
                    <button class="btn btn-orange btn-sm" (click)="act(a, 'publish')">Publish</button>
                  }
                  @if (auth.has(perm.articlesPublish) && a.status === 'Published') {
                    <button class="btn btn-ghost btn-sm" (click)="act(a, 'unpublish')">Unpublish</button>
                  }
                  <button class="btn btn-danger btn-sm" (click)="remove(a)">Delete</button>
                </div>
              </td>
            </tr>
          } @empty {
            <tr><td colspan="7" class="muted">No items match.</td></tr>
          }
        </tbody>
      </table>
    </div>
  `,
})
export class AdminArticles implements OnInit {
  private readonly api = inject(Api);
  protected readonly auth = inject(AuthService);
  protected readonly perm = Perm;

  readonly articles = signal<Article[]>([]);
  readonly query = signal('');
  readonly statusFilter = signal('');
  readonly message = signal('');
  readonly isError = signal(false);

  readonly filtered = computed(() => {
    const q = this.query().trim().toLowerCase();
    const status = this.statusFilter();
    return this.articles().filter(
      (a) =>
        (!status || a.status === status) &&
        (!q || `${a.title} ${a.categoryName}`.toLowerCase().includes(q)),
    );
  });


  ngOnInit(): void {
    this.load();
  }

  act(article: Article, action: 'submit' | 'publish' | 'unpublish'): void {
    this.api.post<Article>(`articles/manage/${article.id}/${action}`).subscribe({
      next: () => this.report(`Article ${action === 'submit' ? 'submitted' : action + 'ed'}.`, false),
      error: (err) => this.report(errorMessage(err), true),
    });
  }

  remove(article: Article): void {
    if (!confirm(`Delete "${article.title}"? This cannot be undone.`)) return;
    this.api.delete(`articles/manage/${article.id}`).subscribe({
      next: () => this.report('Article deleted.', false),
      error: (err) => this.report(errorMessage(err), true),
    });
  }

  private report(text: string, error: boolean): void {
    this.message.set(text);
    this.isError.set(error);
    this.load();
  }

  private load(): void {
    this.api.get<Article[]>('articles/manage').subscribe((a) => this.articles.set(a));
  }
}
