import { Component, DestroyRef, ElementRef, OnInit, ViewChild, AfterViewInit, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { Api } from '../core/api';
import { Article, ListResponse, PriceTier } from '../core/models';
import { SiteService } from '../core/site';
import { formatCount, formatInr } from '../core/format';

const PAGE_SIZE = 12;

@Component({
  selector: 'app-home',
  imports: [RouterLink],
  template: `
    <h1 class="page-title">{{ heading() }}</h1>

    <div class="product-grid">
      @for (a of articles(); track a.id) {
        <div class="product-card">
          <a class="product-link" [routerLink]="['/articles', a.slug]">
            <div class="product-thumb">
              @if (a.images[0]; as img) {
                <img [src]="img.url" [alt]="a.title" loading="lazy" />
              } @else {
                <span class="muted">No image</span>
              }
            </div>
            <div class="product-body">
              <span class="badge">{{ a.categoryName }}</span>
              <h3>{{ a.title }}</h3>
              @if (lowest(a); as low) {
                <p class="muted small">{{ formatCount(a.soldCount) }}+ sold</p>
                <p class="price">from <strong>{{ formatInr(low.unitPriceInr) }}</strong>
                  <span class="muted">{{ site.cny(low.unitPriceInr) }}</span></p>
                <p class="muted small">{{ low.minQuantity }}+ pcs</p>
              } @else {
                <p class="muted small">{{ a.summary }}</p>
              }
            </div>
          </a>
          <div class="product-actions">
            <a class="btn btn-ghost btn-sm" [routerLink]="['/articles', a.slug]">View</a>
            @if (lowest(a)) {
              <a class="btn btn-sm" [routerLink]="['/articles', a.slug]" fragment="buy">Buy</a>
            }
          </div>
        </div>
      } @empty {
        @if (!loading()) {
          <p class="muted">No items found.</p>
        }
      }
    </div>

    <div class="load-more">
      @if (loading()) {
        <span class="muted">Loading…</span>
      } @else if (hasMore()) {
        <button class="btn btn-ghost" (click)="loadMore()">Load more</button>
      }
      <div #sentinel class="sentinel"></div>
    </div>
  `,
  styles: [`
    .product-link { display: flex; flex-direction: column; flex: 1; color: inherit; text-decoration: none; }
    .product-actions { display: flex; gap: .5rem; margin-top: .6rem; }
    .product-actions .btn { flex: 1; text-align: center; }
  `],
})
export class Home implements OnInit, AfterViewInit {
  private readonly api = inject(Api);
  private readonly route = inject(ActivatedRoute);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly site = inject(SiteService);
  protected readonly formatInr = formatInr;
  protected readonly formatCount = formatCount;

  @ViewChild('sentinel') private sentinel?: ElementRef<HTMLElement>;

  readonly articles = signal<Article[]>([]);
  readonly activeCategory = signal('');
  readonly activeQuery = signal('');
  readonly loading = signal(false);
  readonly total = signal(0);
  readonly hasMore = computed(() => this.articles().length < this.total());
  readonly heading = computed(() => (this.activeQuery() ? `Results for "${this.activeQuery()}"` : 'Products from China, landed in India'));

  private page = 0;

  ngOnInit(): void {
    this.site.load();
    this.route.queryParamMap.subscribe((params) => {
      this.activeCategory.set(params.get('category') ?? '');
      this.activeQuery.set((params.get('q') ?? '').trim());
      this.reset();
    });
  }

  ngAfterViewInit(): void {
    if (!this.sentinel || typeof IntersectionObserver === 'undefined') return;
    const observer = new IntersectionObserver(
      (entries) => {
        if (entries.some((e) => e.isIntersecting) && this.hasMore() && !this.loading()) this.loadMore();
      },
      { rootMargin: '200px' },
    );
    observer.observe(this.sentinel.nativeElement);
    this.destroyRef.onDestroy(() => observer.disconnect());
  }

  /** The cheapest tier is the headline "from" price, since unit prices fall with volume. */
  lowest(a: Article): PriceTier | null {
    if (!a.priceTiers.length) return null;
    return a.priceTiers.reduce((best, t) => (t.unitPriceInr < best.unitPriceInr ? t : best));
  }

  loadMore(): void {
    if (this.loading()) return;
    this.loading.set(true);
    this.api
      .get<ListResponse<Article>>('articles', {
        category: this.activeCategory(),
        q: this.activeQuery(),
        page: this.page + 1,
        pageSize: PAGE_SIZE,
      })
      .subscribe({
        next: (r) => {
          this.page = r.page;
          this.total.set(r.total);
          this.articles.update((list) => [...list, ...r.items]);
          this.loading.set(false);
        },
        error: () => this.loading.set(false),
      });
  }

  private reset(): void {
    this.page = 0;
    this.articles.set([]);
    this.total.set(0);
    this.loadMore();
  }
}
