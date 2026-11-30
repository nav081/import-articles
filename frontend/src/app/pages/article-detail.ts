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
import { Article, ArticleImage, CheckoutResponse, LandedCostQuote, Order, UserAddress } from '../core/models';

/** One page for every item. Items with price tiers show the buy box; plain articles show only the content. */
@Component({
  selector: 'app-article-detail',
  imports: [FormsModule, RouterLink, DatePipe],
  template: `
    @if (article(); as a) {
      <nav class="crumbs">
        <a routerLink="/">All products</a> <span class="muted">›</span> <span>{{ a.categoryName }}</span>
      </nav>

      <div class="product-detail" [class.plain]="!buyable()">
        <div class="gallery">
          <div class="gallery-main" (pointerdown)="onSwipeStart($event)" (pointerup)="onSwipeEnd($event)" (pointercancel)="swipeStartX = null">
            @if (activeImage(); as img) {
              <img [src]="img.url" [alt]="a.title" draggable="false" />
            } @else {
              <span class="muted">No image</span>
            }
            @if (a.images.length > 1) {
              <button type="button" class="gallery-nav prev" aria-label="Previous image" (click)="step(-1)">‹</button>
              <button type="button" class="gallery-nav next" aria-label="Next image" (click)="step(1)">›</button>
              <span class="gallery-count">{{ imageIndex() + 1 }} / {{ a.images.length }}</span>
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

        <div class="info">
          <span class="badge">{{ a.categoryName }}</span>
          <h1>{{ a.title }}</h1>
          @if (buyable()) {
            <p class="muted">{{ formatCount(a.soldCount) }}+ sold · {{ a.supplierLocation }}</p>
          } @else {
            <p class="muted">By {{ a.authorName }} · {{ a.publishedAt | date: 'mediumDate' }}</p>
          }
          <p>{{ a.summary }}</p>

          @if (buyable()) {
            <h3>Bulk pricing</h3>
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
            <p class="muted small">Shipped from our China warehouse with inspection included.</p>
          }
        </div>

        @if (buyable()) {
          <aside class="buy-box" id="buy-box">
            @if (quote(); as q) {
              <p class="buy-price"><strong>{{ formatInr(q.landedPerUnitSea) }}</strong> <span class="muted">/pc landed by sea</span></p>
              <p class="small"><strong>{{ formatInr(q.landedPerUnitAir) }}</strong> /pc landed by air</p>
              <p class="muted small">Duty paid estimate. IFC confirms the final price.</p>
            }

            <label class="qty">
              Quantity
              <input type="number" min="1" [ngModel]="quantity()" (ngModelChange)="setQuantity($event)" />
            </label>

            <div class="ship-to">
              <strong>Deliver to</strong>
              @if (!auth.isLoggedIn()) {
                <p class="muted small"><a routerLink="/login">Sign in</a> to choose a delivery address.</p>
              } @else if (addresses().length) {
                <select name="address" [ngModel]="addressId()" (ngModelChange)="addressId.set($event)" aria-label="Delivery address">
                  @for (addr of addresses(); track addr.id) {
                    <option [value]="addr.id">{{ addr.fullName }}, {{ addr.city }} {{ addr.pincode }}</option>
                  }
                </select>
                <a routerLink="/account/addresses" class="small">Manage addresses</a>
              } @else {
                <p class="muted small">You have no delivery address yet.</p>
                <a routerLink="/account/addresses" class="btn btn-ghost btn-sm">Add delivery address</a>
              }
            </div>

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
              <button class="btn" style="width: 100%" [disabled]="auth.isLoggedIn() && !addressId()" (click)="choose()">Buy now</button>
            }
          </aside>
        }
      </div>

      @if (buyable() && quote(); as q) {
        <section class="card breakdown-card">
          <div class="breakdown-head">
            <div>
              <h2>Landed cost breakdown</h2>
              <p class="muted small">Estimate for {{ q.quantity }} pcs, duty paid to India</p>
            </div>
          </div>
          <div class="table-wrap">
            <table class="breakdown">
              <thead>
                <tr><th>Item</th><th class="num-col">By air</th><th class="num-col">By sea</th></tr>
              </thead>
              <tbody>
                @for (line of q.lines; track line.label) {
                  <tr [class.total-row]="isTotal(line.label)">
                    <td>{{ line.label }}</td>
                    <td class="num-col num">{{ formatInr(line.air) }}</td>
                    <td class="num-col num">{{ formatInr(line.sea) }}</td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
          <p class="muted small breakdown-note">Rounded up to whole rupees. IFC confirms the final price before dispatch.</p>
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
    .crumbs { font-size: .85rem; margin: .5rem 0; }
    .product-detail { display: grid; grid-template-columns: minmax(0, 420px) minmax(0, 1fr) 260px; gap: 1.5rem; align-items: start; }
    .product-detail.plain { grid-template-columns: minmax(0, 420px) minmax(0, 1fr); }
    .info h1 { font-size: 1.5rem; font-weight: 400; margin: .4rem 0; }
    .gallery-main { position: relative; aspect-ratio: 1; display: grid; place-items: center; background: #f6f6f6; border-radius: 8px; touch-action: pan-y; user-select: none; overflow: hidden; }
    .gallery-main img { max-width: 100%; max-height: 100%; object-fit: contain; }
    .gallery-nav {
      position: absolute; top: 50%; transform: translateY(-50%); width: 36px; height: 36px; border-radius: 50%;
      border: 1px solid #ddd; background: rgba(255, 255, 255, .92); font-size: 1.4rem; line-height: 1; cursor: pointer;
    }
    .gallery-nav.prev { left: .5rem; }
    .gallery-nav.next { right: .5rem; }
    .gallery-count { position: absolute; bottom: .5rem; right: .6rem; font-size: .75rem; background: rgba(255, 255, 255, .9); padding: .1rem .45rem; border-radius: 4px; }
    .gallery-thumbs { display: flex; gap: .5rem; margin-top: .5rem; flex-wrap: wrap; }
    .thumb { width: 56px; height: 56px; padding: 0; border: 1px solid #ddd; border-radius: 4px; background: #fff; cursor: pointer; }
    .thumb.active { border-color: var(--accent); box-shadow: 0 0 0 1px var(--accent); }
    .thumb img { width: 100%; height: 100%; object-fit: cover; }
    .tiers tr.active td { font-weight: 700; color: var(--danger); }
    .buy-box { border: 1px solid #ddd; border-radius: 8px; padding: 1rem; position: sticky; top: 110px; display: grid; gap: .75rem; }
    .buy-price { font-size: 1.4rem; margin: 0; }
    .qty input { width: 100px; margin-left: .5rem; }
    .ship-to { display: grid; gap: .35rem; font-size: .9rem; }
    .ship-to select { width: 100%; }
    .plain .info { max-width: 760px; }
    .breakdown-card { padding: 1.25rem 1.25rem 1rem; }
    .breakdown-card h2 { margin: 0; font-size: 1.15rem; }
    .breakdown-head { margin-bottom: .9rem; }
    .breakdown-head p { margin: .2rem 0 0; }
    .breakdown { font-size: .92rem; }
    .breakdown th { font-size: .75rem; padding: .7rem .9rem; background: #f8fafc; }
    .breakdown td { padding: .6rem .9rem; border-bottom: 1px solid #f1f5f9; }
    .breakdown tbody tr:last-child td { border-bottom: 0; }
    .breakdown .num-col { text-align: right; width: 22%; }
    .breakdown .total-row td { font-weight: 700; background: #eef2ff; color: var(--accent); border-top: 1px solid #c7d2fe; }
    .breakdown-note { margin: .75rem 0 0; }
    @media (max-width: 1000px) {
      .product-detail, .product-detail.plain { grid-template-columns: 1fr; }
      .buy-box { position: static; }
    }
    @media (max-width: 640px) {
      .gallery-main { aspect-ratio: 4 / 3; }
      .breakdown th, .breakdown td { padding: .5rem .6rem; }
      .breakdown .num-col { width: auto; }
    }
  `],
})
export class ArticleDetail implements OnInit {
  private readonly api = inject(Api);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  protected readonly auth = inject(AuthService);
  protected readonly site = inject(SiteService);
  protected readonly formatInr = formatInr;
  protected readonly formatCount = formatCount;

  protected isTotal(label: string): boolean {
    return label.startsWith('Total');
  }

  readonly article = signal<Article | null>(null);
  readonly notFound = signal(false);
  readonly buyable = computed(() => (this.article()?.priceTiers.length ?? 0) > 0);
  readonly activeImage = signal<ArticleImage | null>(null);
  readonly imageIndex = computed(() => {
    const images = this.article()?.images ?? [];
    return Math.max(0, images.findIndex((i) => i.id === this.activeImage()?.id));
  });
  swipeStartX: number | null = null;
  readonly quantity = signal(1);
  readonly quote = signal<LandedCostQuote | null>(null);
  readonly selected = signal(false);
  readonly gateways = signal<string[]>([]);
  readonly busy = signal(false);
  readonly error = signal('');
  readonly addresses = signal<UserAddress[]>([]);
  readonly addressId = signal('');

  private readonly quantityChanged = new Subject<number>();

  ngOnInit(): void {
    this.site.load();

    if (this.auth.isLoggedIn()) {
      this.api.get<UserAddress[]>('me/addresses').subscribe((list) => {
        this.addresses.set(list);
        this.addressId.set((list.find((a) => a.isDefault) ?? list[0])?.id ?? '');
      });
    }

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
          if (this.route.snapshot.fragment === 'buy') {
            setTimeout(() => document.getElementById('buy-box')?.scrollIntoView({ behavior: 'smooth', block: 'start' }));
          }
        },
        error: () => this.notFound.set(true),
      });
  }

  step(delta: number): void {
    const images = this.article()?.images ?? [];
    if (!images.length) return;
    this.activeImage.set(images[(this.imageIndex() + delta + images.length) % images.length]);
  }

  onSwipeStart(event: PointerEvent): void {
    this.swipeStartX = event.clientX;
  }

  onSwipeEnd(event: PointerEvent): void {
    if (this.swipeStartX === null) return;
    const dx = event.clientX - this.swipeStartX;
    this.swipeStartX = null;
    if (Math.abs(dx) >= 40) this.step(dx < 0 ? 1 : -1);
  }

  total(): number {
    const q = this.quote();
    return q ? q.orderTotalInr : 0;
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
    if (!this.addressId()) {
      this.error.set('Add a delivery address before paying.');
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
    this.api
      .post<CheckoutResponse>('orders', { articleId: article.id, quantity: this.quantity(), gateway, addressId: this.addressId() })
      .subscribe({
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
      next: () => this.router.navigate(['/account/orders']),
      error: (err) => {
        this.error.set(errorMessage(err, 'We could not verify your payment.'));
        this.busy.set(false);
      },
    });
  }
}
