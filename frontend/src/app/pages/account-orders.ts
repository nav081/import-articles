import { Component, OnInit, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { Api } from '../core/api';
import { Order } from '../core/models';

@Component({
  selector: 'app-account-orders',
  imports: [RouterLink, DatePipe],
  template: `
    <p class="muted"><a routerLink="/account">← Your account</a></p>
    <h1>Your orders</h1>
    @if (orders().length) {
      <div class="table-wrap">
        <table>
          <thead>
            <tr><th>Item</th><th>Ship to</th><th>Amount</th><th>Gateway</th><th>Status</th><th>Date</th></tr>
          </thead>
          <tbody>
            @for (o of orders(); track o.id) {
              <tr>
                <td>{{ o.articleTitle }} × {{ o.quantity }}</td>
                <td class="small">
                  @if (o.shippingAddress; as s) {
                    {{ s.fullName }}, {{ s.city }} {{ s.pincode }}
                  } @else {
                    <span class="muted">—</span>
                  }
                </td>
                <td>{{ o.amount }} {{ o.currency }}</td>
                <td>{{ o.gateway }}</td>
                <td>
                  <span class="badge" [class.badge-ok]="o.status === 'Paid'" [class.badge-warn]="o.status !== 'Paid'">
                    {{ o.status }}
                  </span>
                </td>
                <td>{{ o.createdAt | date: 'mediumDate' }}</td>
              </tr>
            }
          </tbody>
        </table>
      </div>
    } @else {
      <p class="muted">No orders yet. <a routerLink="/">Browse products</a></p>
    }
  `,
})
export class AccountOrders implements OnInit {
  private readonly api = inject(Api);
  readonly orders = signal<Order[]>([]);

  ngOnInit(): void {
    this.api.get<Order[]>('orders/mine').subscribe((o) => this.orders.set(o));
  }
}
