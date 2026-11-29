import { Component, DestroyRef, ElementRef, OnInit, ViewChild, AfterViewInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Api } from '../core/api';
import { Article, Category, ListResponse, PriceTier } from '../core/models';
import { SiteService } from '../core/site';
import { formatCount, formatInr } from '../core/format';

const PAGE_SIZE = 12;

@Component({
  selector: 'app-home',
  imports: [RouterLink, FormsModule],
  template: `
    <section class="hero">
      <h1>Source products from China, landed in India</h1>
      <p class="muted">Factory prices with door-to-door delivery, duty and GST handled for you.</p>
      <form class="search" (ngSubmit)="search()">
        <input name="q" [(ngModel)]="query" placeholder="Search products" />
        <button class="btn" type="submit">Search</button>
      </form>
    </section>

    <div class="chips">
      <button class="chip" [class.active]="!activeCategory()" (click)="pickCategory('')">All</button>
      @for (c of categories(); track c.id) {
        <button class="chip" [class.active]="activeCategory() === c.slug" (click)="pickCategory(c.slug)">{{ c.name }}</button>
      }
    </div>

    <div class="product-grid">
      @for (a of articles(); track a.id) {
        <a class="product-card" [routerLink]="['/articles', a.slug]">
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
})
export class Home implements OnInit, AfterViewInit {
  private readonly api = inject(Api);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly site = inject(SiteService);
  protected readonly formatInr = formatInr;
  protected readonly formatCount = formatCount;

  @ViewChild('sentinel') private sentinel?: ElementRef<HTMLElement>;

  readonly categories = signal<Category[]>([]);
  readonly articles = signal<Article[]>([]);
  readonly activeCategory = signal('');
  readonly loading = signal(false);
  readonly total = signal(0);
  readonly hasMore = computed(() => this.articles().length < this.total());

  query = '';
  private activeQuery = '';
  private page = 0;

  ngOnInit(): void {
    this.site.load();
    this.api.get<Category[]>('categories').subscribe((c) => this.categories.set(c));
    this.reset();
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

  pickCategory(slug: string): void {
    this.activeCategory.set(slug);
    this.reset();
  }

  search(): void {
    this.activeQuery = this.query.trim();
    this.reset();
  }

  loadMore(): void {
    if (this.loading()) return;
    this.loading.set(true);
    this.api
      .get<ListResponse<Article>>('articles', {
        category: this.activeCategory(),
        q: this.activeQuery,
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
