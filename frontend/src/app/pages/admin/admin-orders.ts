import { Component, OnInit, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { Api } from '../../core/api';
import { Order } from '../../core/models';

@Component({
  selector: 'app-admin-orders',
  imports: [DatePipe],
  template: `
    <h1>Orders</h1>
    <table>
      <thead>
        <tr><th>Date</th><th>Member</th><th>Item</th><th>Amount</th><th>Gateway</th><th>Status</th><th>Payment ID</th></tr>
      </thead>
      <tbody>
        @for (o of orders(); track o.id) {
          <tr>
            <td>{{ o.createdAt | date: 'short' }}</td>
            <td>{{ o.userEmail }}</td>
            <td>{{ o.articleTitle }} × {{ o.quantity }}</td>
            <td>{{ o.amount }} {{ o.currency }}</td>
            <td>{{ o.gateway }}</td>
            <td>
              <span class="badge" [class.badge-ok]="o.status === 'Paid'" [class.badge-warn]="o.status !== 'Paid'">
                {{ o.status }}
              </span>
            </td>
            <td class="muted">{{ o.gatewayPaymentId || '—' }}</td>
          </tr>
        } @empty {
          <tr><td colspan="7" class="muted">No orders yet.</td></tr>
        }
      </tbody>
    </table>
  `,
})
export class AdminOrders implements OnInit {
  private readonly api = inject(Api);
  readonly orders = signal<Order[]>([]);

  ngOnInit(): void {
    this.api.get<Order[]>('orders').subscribe((o) => this.orders.set(o));
  }
}
