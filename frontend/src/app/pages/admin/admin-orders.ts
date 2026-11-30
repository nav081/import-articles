import { Component, OnInit, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Api, errorMessage } from '../../core/api';
import { AuthService } from '../../core/auth';
import { Analytics, NEXT_ORDER_STATUSES, Order, OrderStatus, Perm } from '../../core/models';

@Component({
  selector: 'app-admin-orders',
  imports: [DatePipe, DecimalPipe, FormsModule],
  template: `
    <h1>Orders</h1>
    @if (message()) {
      <div class="alert" [class.alert-error]="isError()" [class.alert-ok]="!isError()">{{ message() }}</div>
    }
    @if (analytics(); as a) {
      <div class="stats-row">
        <div class="stat-card"><span class="label">Orders</span><span class="stat">{{ a.totalOrders }}</span></div>
        <div class="stat-card"><span class="label">Revenue</span><span class="stat">{{ a.revenue | number: '1.0-2' }}</span></div>
        <div class="stat-card"><span class="label">Refunded</span><span class="stat">{{ a.refunded | number: '1.0-2' }}</span></div>
        <div class="stat-card"><span class="label">Abandoned checkouts</span><span class="stat">{{ a.abandonedCheckouts }}</span></div>
      </div>
      @for (w of a.warnings; track w) {
        <div class="alert alert-error">{{ w }}</div>
      }
    }
    <div class="table-wrap">
      <table>
        <thead>
          <tr><th>Date</th><th>Member</th><th>Item</th><th>Ship to</th><th>Amount</th><th>Gateway</th><th>Status</th><th>Update</th></tr>
        </thead>
        <tbody>
          @for (o of orders(); track o.id) {
            <tr>
              <td>{{ o.createdAt | date: 'short' }}</td>
              <td>{{ o.userEmail }}</td>
              <td>{{ o.articleTitle }} × {{ o.quantity }}</td>
              <td class="small">
                @if (o.shippingAddress; as s) {
                  {{ s.fullName }}, {{ s.line1 }}, {{ s.city }}, {{ s.state }} {{ s.pincode }}<br />
                  <span class="muted">{{ s.phone }}</span>
                } @else {
                  <span class="muted">—</span>
                }
              </td>
              <td>{{ o.amount }} {{ o.currency }}</td>
              <td>{{ o.gateway }}</td>
              <td>
                <span class="badge" [class.badge-ok]="o.status === 'Paid' || o.status === 'Delivered'" [class.badge-warn]="o.status === 'Cancelled' || o.status === 'Refunded'">
                  {{ o.status }}
                </span>
                @if (o.gatewayPaymentId) { <div class="muted small">{{ o.gatewayPaymentId }}</div> }
                @if (o.trackingNumber) { <div class="muted small">{{ o.carrier }} · {{ o.trackingNumber }}</div> }
              </td>
              <td>
                @if (nextStatuses(o.status).length) {
                  <select [name]="'status-' + o.id" [(ngModel)]="pending[o.id]" aria-label="New status">
                    <option value="">Choose…</option>
                    @for (s of nextStatuses(o.status); track s) {
                      <option [value]="s">{{ s }}</option>
                    }
                  </select>
                  @if (pending[o.id] === 'Shipped') {
                    <input [name]="'carrier-' + o.id" [(ngModel)]="carriers[o.id]" placeholder="Carrier" aria-label="Carrier" />
                    <input [name]="'tracking-' + o.id" [(ngModel)]="trackings[o.id]" placeholder="Tracking number" aria-label="Tracking number" />
                  }
                  <button class="btn" type="button" [disabled]="!pending[o.id]" (click)="updateStatus(o)">Update</button>
                } @else {
                  <span class="muted">—</span>
                }
                <div class="row-actions">
                  @if (o.gatewayPaymentId) {
                    <button class="btn btn-ghost" type="button" (click)="invoice(o)">Invoice</button>
                  }
                  @if (o.refundRequest?.status === 'Requested') {
                    <div class="muted small">Refund request: “{{ o.refundRequest?.reason }}”</div>
                  }
                  @if (canRefund(o)) {
                    <button class="btn" type="button" (click)="refund(o)">Approve &amp; refund</button>
                    <button class="btn btn-ghost" type="button" (click)="reject(o)">Reject request</button>
                  }
                </div>
              </td>
            </tr>
          } @empty {
            <tr><td colspan="8" class="muted">No orders yet.</td></tr>
          }
        </tbody>
      </table>
    </div>
  `,
})
export class AdminOrders implements OnInit {
  private readonly api = inject(Api);
  private readonly auth = inject(AuthService);
  readonly orders = signal<Order[]>([]);
  readonly analytics = signal<Analytics | null>(null);
  readonly message = signal('');
  readonly isError = signal(false);
  pending: Record<string, string> = {};
  carriers: Record<string, string> = {};
  trackings: Record<string, string> = {};

  ngOnInit(): void {
    this.load();
  }

  nextStatuses(status: OrderStatus): OrderStatus[] {
    return NEXT_ORDER_STATUSES[status] ?? [];
  }

  canRefund(order: Order): boolean {
    return this.auth.has(Perm.ordersRefund) && order.refundRequest?.status === 'Requested';
  }

  updateStatus(order: Order): void {
    const next = this.pending[order.id];
    if (!next) return;
    const body: { status: string; carrier?: string; trackingNumber?: string } = { status: next };
    if (next === 'Shipped') {
      body.carrier = this.carriers[order.id]?.trim() || undefined;
      body.trackingNumber = this.trackings[order.id]?.trim() || undefined;
    }
    this.api.put<Order>(`orders/${order.id}/status`, body).subscribe({
      next: () => {
        this.report(`Order moved to ${next}.`, false);
        this.load();
      },
      error: (err) => this.report(errorMessage(err), true),
    });
  }

  refund(order: Order): void {
    const refundable = +(order.amount - order.taxAmount).toFixed(2);
    if (!confirm(`Refund ${refundable} ${order.currency} to the customer through ${order.gateway}? GST of ${order.taxAmount} is not refunded. This cannot be undone.`)) return;
    this.api.post<Order>(`orders/${order.id}/refund`).subscribe({
      next: () => {
        this.report('Refund issued.', false);
        this.load();
      },
      error: (err) => this.report(errorMessage(err), true),
    });
  }

  reject(order: Order): void {
    const note = prompt('Reason for declining (shown to the customer):') ?? null;
    if (note === null) return;
    this.api.post<Order>(`orders/${order.id}/refund-request/reject`, { note }).subscribe({
      next: () => {
        this.report('Refund request declined.', false);
        this.load();
      },
      error: (err) => this.report(errorMessage(err), true),
    });
  }

  invoice(order: Order): void {
    this.api.blob(`orders/${order.id}/invoice`).subscribe({
      next: (blob) => {
        const url = URL.createObjectURL(blob);
        window.open(url, '_blank');
        setTimeout(() => URL.revokeObjectURL(url), 60_000);
      },
      error: (err) => this.report(errorMessage(err), true),
    });
  }

  private load(): void {
    this.api.get<Order[]>('orders').subscribe((o) => {
      this.orders.set(o);
      this.pending = {};
      this.carriers = {};
      this.trackings = {};
    });
    this.api.get<Analytics>('admin/analytics').subscribe({
      next: (a) => this.analytics.set(a),
      error: () => this.analytics.set(null),
    });
  }

  private report(text: string, error: boolean): void {
    this.message.set(text);
    this.isError.set(error);
  }
}
