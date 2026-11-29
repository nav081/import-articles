import { Component, OnInit, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { Api, errorMessage } from '../core/api';
import { Order } from '../core/models';

@Component({
  selector: 'app-checkout-result',
  imports: [RouterLink],
  template: `
    <div style="max-width: 560px; margin: 2rem auto">
      @if (cancelled) {
        <h1>Payment cancelled</h1>
        <p class="muted">No charge was made. You can try again from the item page.</p>
        <a routerLink="/" class="btn">Back to products</a>
      } @else if (order(); as o) {
        <h1>Payment received</h1>
        <p class="muted">Thanks for your order. {{ o.quantity }} pcs of {{ o.articleTitle }} are confirmed.</p>
        <a routerLink="/account" class="btn">Go to my account</a>
      } @else if (error()) {
        <div class="alert alert-error">{{ error() }}</div>
        <a routerLink="/">Back to products</a>
      } @else {
        <p class="muted">Confirming your payment…</p>
      }
    </div>
  `,
})
export class CheckoutResult implements OnInit {
  private readonly api = inject(Api);
  private readonly route = inject(ActivatedRoute);

  readonly order = signal<Order | null>(null);
  readonly error = signal('');
  cancelled = false;

  ngOnInit(): void {
    this.cancelled = this.route.snapshot.data['cancelled'] === true;
    const orderId = this.route.snapshot.queryParamMap.get('orderId');
    if (this.cancelled || !orderId) return;
    this.api.post<Order>(`orders/${orderId}/confirm`).subscribe({
      next: (o) => this.order.set(o),
      error: (err) =>
        this.error.set(errorMessage(err, 'We could not confirm this payment. If you were charged, contact support.')),
    });
  }
}
