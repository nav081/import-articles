import { Component, OnInit, inject, signal, computed } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { DatePipe } from '@angular/common';
import { Subject, switchMap } from 'rxjs';
import { Api, errorMessage } from '../core/api';
import { AuthService } from '../core/auth';
import { formatCount, formatInr } from '../core/format';
import { loadRazorpay } from '../core/razorpay';
import { SiteService } from '../core/site';
import { Article, ArticleImage, CheckoutResponse, LandedCostQuote, Order } from '../core/models';

/** One page for every item. Items with price tiers show the buy box; plain articles show only the content. */
@Component({
  selector: 'app-article-detail',
  imports: [FormsModule, RouterLink, DatePipe],
  template: `
    @if (article(); as a) {
      <p><a routerLink="/">← Back to all products</a></p>

      <div class="product-detail" [class.plain]="!buyable()">
        <div class="gallery">
          <div class="gallery-main">
            @if (activeImage(); as img) {
              <img [src]="img.url" [alt]="a.title" />
            } @else {
              <span class="muted">No image</span>
            }
          </div>
          @if (a.images.length > 1) {
            <div class="gallery-thumbs">
              @for (img of a.images; track img.id) {
                <button type="button" class="thumb" [class.active]="img.id === activeImage()?.id" (click)="activeImage.set(img)">
                  <img [src]="img.url" [alt]="a.title" loading="lazy" />
                </button>
              }
            </div>
          }
        </div>

        <div>
          <span class="badge">{{ a.categoryName }}</span>
          <h1>{{ a.title }}</h1>
          @if (buyable()) {
            <p class="muted">{{ formatCount(a.soldCount) }}+ sold · {{ a.supplierLocation }}</p>
          } @else {
            <p class="muted">By {{ a.authorName }} · {{ a.publishedAt | date: 'mediumDate' }}</p>
          }
          <p>{{ a.summary }}</p>

          @if (buyable()) {
            <table class="tiers">
              <tbody>
                @for (t of a.priceTiers; track t.minQuantity) {
                  <tr [class.active]="quote()?.unitPriceInr === t.unitPriceInr">
                    <td>≥{{ t.minQuantity }} pcs</td>
                    <td><strong>{{ formatInr(t.unitPriceInr) }}</strong> <span class="muted">{{ site.cny(t.unitPriceInr) }}</span></td>
                  </tr>
                }
              </tbody>
            </table>

            <label class="qty">
              Quantity
              <input type="number" min="1" [ngModel]="quantity()" (ngModelChange)="setQuantity($event)" />
            </label>

            @if (quote(); as q) {
              <div class="landed">
                <p><span class="muted">Landed by sea (duty paid)</span>
                  <strong>{{ formatInr(q.landedPerUnitSea) }}</strong>/pc <span class="muted">{{ site.cny(q.landedPerUnitSea) }}</span></p>
                <p><span class="muted">Landed by air (duty paid)</span>
                  <strong>{{ formatInr(q.landedPerUnitAir) }}</strong>/pc <span class="muted">{{ site.cny(q.landedPerUnitAir) }}</span></p>
                <p class="muted small">Estimate only. IFC confirms the final price.</p>
              </div>
            }

            @if (error()) {
              <div class="alert alert-error">{{ error() }}</div>
            }

            @if (selected()) {
              <div class="stack">
                <p>Order total: <strong>{{ formatInr(total()) }}</strong> for {{ quantity() }} pcs</p>
                @for (g of gateways(); track g) {
                  <button class="btn" style="width: 100%" [disabled]="busy()" (click)="buy(a, g)">
                    Pay with {{ gatewayLabel(g) }}
                  </button>
                } @empty {
                  <p class="muted">No payment method is configured yet.</p>
                }
              </div>
            } @else {
              <button class="btn" style="width: 100%" (click)="choose()">Buy now</button>
            }
          }
        </div>
      </div>

      @if (buyable() && quote(); as q) {
        <section class="card">
          <h2>Landed cost breakdown ({{ q.quantity }} pcs)</h2>
          <table class="breakdown">
            <thead><tr><th>Item</th><th>By air</th><th>By sea</th></tr></thead>
            <tbody>
              @for (line of q.lines; track line.label) {
                <tr><td>{{ line.label }}</td><td>{{ formatInr(line.air) }}</td><td>{{ formatInr(line.sea) }}</td></tr>
              }
            </tbody>
          </table>
        </section>
      }

      <section class="card prose">
        <h2>{{ buyable() ? 'Product description' : 'Article' }}</h2>
        <div class="article-body" [innerHTML]="a.content"></div>
        @if (a.attributes.length) {
          <ul>
            @for (attr of a.attributes; track $index) {
              <li>{{ attr }}</li>
            }
          </ul>
        }
        @if (buyable()) {
          <p><strong>Supplier:</strong> {{ a.supplierName }}, {{ a.supplierLocation }}</p>
          @if (a.hsCode) {
            <p><strong>HS code:</strong> {{ a.hsCode }}</p>
          }
        }
      </section>

      @if (a.faqs.length) {
        <section class="card">
          <h2>FAQ</h2>
          @for (f of a.faqs; track $index) {
            <h3>{{ f.question }}</h3>
            <p class="muted">{{ f.answer }}</p>
          }
        </section>
      }
    } @else if (notFound()) {
      <p class="muted">This item could not be found.</p>
      <a routerLink="/">Back to all products</a>
    }
  `,
  styles: [`
    .product-detail { display: grid; grid-template-columns: minmax(0, 1fr) minmax(0, 1fr); gap: 2rem; }
    .product-detail.plain { grid-template-columns: 1fr; max-width: 760px; margin: 0 auto; }
    .gallery-main { aspect-ratio: 1; display: grid; place-items: center; background: #f6f6f6; }
    .gallery-main img { max-width: 100%; max-height: 100%; object-fit: contain; }
    .gallery-thumbs { display: flex; gap: .5rem; margin-top: .5rem; flex-wrap: wrap; }
    .thumb { width: 64px; height: 64px; padding: 0; border: 1px solid #ddd; background: #fff; cursor: pointer; }
    .thumb.active { border-color: #222; }
    .thumb img { width: 100%; height: 100%; object-fit: cover; }
    .tiers tr.active td { font-weight: 600; }
    .qty input { width: 120px; margin-left: .5rem; }
    @media (max-width: 800px) { .product-detail { grid-template-columns: 1fr; } }
  `],
})
export class ArticleDetail implements OnInit {
  private readonly api = inject(Api);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly auth = inject(AuthService);
  protected readonly site = inject(SiteService);
  protected readonly formatInr = formatInr;
  protected readonly formatCount = formatCount;

  readonly article = signal<Article | null>(null);
  readonly notFound = signal(false);
  readonly buyable = computed(() => (this.article()?.priceTiers.length ?? 0) > 0);
  readonly activeImage = signal<ArticleImage | null>(null);
  readonly quantity = signal(1);
  readonly quote = signal<LandedCostQuote | null>(null);
  readonly selected = signal(false);
  readonly gateways = signal<string[]>([]);
  readonly busy = signal(false);
  readonly error = signal('');

  private readonly quantityChanged = new Subject<number>();

  ngOnInit(): void {
    this.site.load();

    this.quantityChanged
      .pipe(switchMap((q) => this.api.get<LandedCostQuote>(`articles/${this.article()?.slug}/landed-cost`, { quantity: q })))
      .subscribe((q) => this.quote.set(q));

    this.route.paramMap
      .pipe(switchMap((params) => this.api.get<Article>(`articles/${params.get('slug')}`)))
      .subscribe({
        next: (a) => {
          this.article.set(a);
          this.activeImage.set(a.images[0] ?? null);
          this.selected.set(false);
          this.error.set('');
          if (a.priceTiers.length) {
            this.quantity.set(a.priceTiers[0].minQuantity);
            this.quantityChanged.next(this.quantity());
          }
        },
        error: () => this.notFound.set(true),
      });
  }

  total(): number {
    const q = this.quote();
    return q ? Math.ceil(q.unitPriceInr * this.quantity()) : 0;
  }

  setQuantity(value: number): void {
    const qty = Math.max(1, Math.floor(Number(value) || 1));
    this.quantity.set(qty);
    this.quantityChanged.next(qty);
  }

  choose(): void {
    if (!this.auth.isLoggedIn()) {
      this.router.navigate(['/login'], { queryParams: { returnUrl: this.router.url } });
      return;
    }
    this.error.set('');
    this.selected.set(true);
    this.api.get<string[]>('payments/gateways', { currency: 'INR' }).subscribe((g) => this.gateways.set(g));
  }

  gatewayLabel(gateway: string): string {
    return { stripe: 'card (Stripe)', paypal: 'PayPal', razorpay: 'UPI / cards (Razorpay)' }[gateway] ?? gateway;
  }

  buy(article: Article, gateway: string): void {
    this.error.set('');
    this.busy.set(true);
    this.api.post<CheckoutResponse>('orders', { articleId: article.id, quantity: this.quantity(), gateway }).subscribe({
      next: ({ order, checkout }) => {
        if (checkout.type === 'redirect' && checkout.redirectUrl) {
          window.location.href = checkout.redirectUrl;
          return;
        }
        this.openRazorpay(article, order, checkout.gatewayOrderId!, checkout.keyId!);
      },
      error: (err) => {
        this.error.set(errorMessage(err));
        this.busy.set(false);
      },
    });
  }

  private async openRazorpay(article: Article, order: Order, gatewayOrderId: string, keyId: string): Promise<void> {
    try {
      const Razorpay = await loadRazorpay();
      new Razorpay({
        key: keyId,
        order_id: gatewayOrderId,
        amount: Math.round(order.amount * 100),
        currency: 'INR',
        name: 'Import Articles',
        description: `${article.title} × ${order.quantity}`,
        prefill: { email: this.auth.user()?.email },
        handler: (resp: { razorpay_payment_id: string; razorpay_signature: string }) =>
          this.confirmRazorpay(order.id, resp.razorpay_payment_id, resp.razorpay_signature),
        modal: { ondismiss: () => this.busy.set(false) },
      }).open();
    } catch (err) {
      this.error.set(err instanceof Error ? err.message : 'Could not open Razorpay.');
      this.busy.set(false);
    }
  }

  private confirmRazorpay(orderId: string, paymentId: string, signature: string): void {
    this.api.post<Order>(`orders/${orderId}/confirm`, { paymentId, signature }).subscribe({
      next: () => this.router.navigate(['/account']),
      error: (err) => {
        this.error.set(errorMessage(err, 'We could not verify your payment.'));
        this.busy.set(false);
      },
    });
  }
}
