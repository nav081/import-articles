import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink, RouterOutlet } from '@angular/router';
import { Subject, catchError, debounceTime, map, of, switchMap } from 'rxjs';
import { Api } from './core/api';
import { AuthService } from './core/auth';
import { formatInr } from './core/format';
import { Article, Category, ListResponse, Perm } from './core/models';
import { SiteService } from './core/site';

const SUGGESTION_MIN_CHARS = 2;
const SUGGESTION_COUNT = 6;

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, FormsModule],
  templateUrl: './app.html',
  styleUrl: './app.scss'
})
export class App implements OnInit {
  protected readonly auth = inject(AuthService);
  protected readonly site = inject(SiteService);
  protected readonly perm = Perm;
  protected readonly formatInr = formatInr;
  protected readonly year = new Date().getFullYear();
  protected readonly categories = signal<Category[]>([]);
  protected readonly suggestions = signal<Article[]>([]);
  protected readonly suggestOpen = signal(false);
  protected searchQuery = '';
  protected searchCategory = '';
  private readonly api = inject(Api);
  private readonly router = inject(Router);
  private readonly queryText$ = new Subject<string>();

  ngOnInit(): void {
    this.site.load();
    this.api.get<Category[]>('categories').subscribe((c) => this.categories.set(c));
    this.queryText$
      .pipe(
        debounceTime(250),
        map((q) => q.trim()),
        switchMap((q) =>
          q.length < SUGGESTION_MIN_CHARS
            ? of(null)
            : this.api
                .get<ListResponse<Article>>('articles', { q, pageSize: SUGGESTION_COUNT })
                .pipe(catchError(() => of(null))),
        ),
      )
      .subscribe((r) => this.suggestions.set(r?.items ?? []));
  }

  protected onQueryChange(value: string): void {
    this.suggestOpen.set(true);
    this.queryText$.next(value);
  }

  protected closeSuggestions(): void {
    this.suggestOpen.set(false);
  }

  /** Keeps the dropdown open while focus stays inside the search box. */
  protected onSearchFocusOut(event: FocusEvent): void {
    const next = event.relatedTarget as Node | null;
    if (!next || !(event.currentTarget as HTMLElement).contains(next)) this.closeSuggestions();
  }

  protected fromPrice(a: Article): number | null {
    return a.priceTiers.length ? Math.min(...a.priceTiers.map((t) => t.unitPriceInr)) : null;
  }

  protected search(): void {
    this.closeSuggestions();
    this.router.navigate(['/'], {
      queryParams: {
        q: this.searchQuery.trim() || null,
        category: this.searchCategory || null,
      },
    });
  }

  protected logout(event: Event): void {
    event.preventDefault();
    this.auth.logout();
    this.router.navigateByUrl('/');
  }

  protected scrollToTop(event: Event): void {
    event.preventDefault();
    window.scrollTo({ top: 0, behavior: 'smooth' });
  }
}
