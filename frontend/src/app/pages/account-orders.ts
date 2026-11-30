import { Component, OnInit, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Api, errorMessage } from '../core/api';
import { MemberOrder } from '../core/models';

@Component({
  selector: 'app-account-orders',
  imports: [RouterLink, DatePipe, FormsModule],
  template: `
    <p class="muted"><a routerLink="/account">← Your account</a></p>
    <h1>Your orders</h1>
    @if (message()) {
      <div class="alert" [class.alert-error]="isError()" [class.alert-ok]="!isError()">{{ message() }}</div>
    }
    @if (orders().length) {
      <div class="table-wrap">
        <table>
          <thead>
            <tr><th>Item</th><th>Ship to</th><th>Amount</th><th>Gateway</th><th>Status</th><th>Date</th><th></th></tr>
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
                  <span class="badge" [class.badge-ok]="o.status === 'Paid' || o.status === 'Delivered'" [class.badge-warn]="o.status === 'Cancelled' || o.status === 'Refunded'">
                    {{ o.status }}
                  </span>
                  @if (o.trackingNumber) {
                    <div class="muted small">{{ o.carrier }} · {{ o.trackingNumber }}</div>
                  }
                  @if (o.refundRequest; as r) {
                    <div class="muted small">
                      Refund {{ r.status === 'Requested' ? 'requested' : r.status === 'Rejected' ? 'declined' : 'issued' }}
                      @if (r.reviewNote) { · {{ r.reviewNote }} }
                    </div>
                  }
                </td>
                <td>{{ o.createdAt | date: 'mediumDate' }}</td>
                <td>
                  @if (o.canDownloadInvoice) {
                    <button class="btn btn-ghost" type="button" (click)="invoice(o)">Invoice</button>
                  }
                  @if (o.canRequestRefund) {
                    @if (refundFor() === o.id) {
                      <div class="refund-form">
                        <textarea [name]="'reason-' + o.id" [(ngModel)]="reasons[o.id]" rows="2" maxlength="500" placeholder="Why do you want a refund?" aria-label="Refund reason"></textarea>
                        <button class="btn" type="button" [disabled]="!reasons[o.id]?.trim()" (click)="submitRefund(o)">Send request</button>
                        <button class="btn btn-ghost" type="button" (click)="refundFor.set('')">Cancel</button>
                      </div>
                    } @else {
                      <button class="btn btn-ghost" type="button" (click)="refundFor.set(o.id)">Request refund</button>
                    }
                  }
                </td>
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
  readonly orders = signal<MemberOrder[]>([]);
  readonly refundFor = signal('');
  readonly message = signal('');
  readonly isError = signal(false);
  reasons: Record<string, string> = {};

  ngOnInit(): void {
    this.load();
  }

  submitRefund(order: MemberOrder): void {
    const reason = this.reasons[order.id]?.trim();
    if (!reason) return;
    this.api.post<MemberOrder>(`orders/${order.id}/refund-request`, { reason }).subscribe({
      next: () => {
        this.refundFor.set('');
        this.report('Refund request sent. We will review it shortly.', false);
        this.load();
      },
      error: (err) => this.report(errorMessage(err), true),
    });
  }

  invoice(order: MemberOrder): void {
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
    this.api.get<MemberOrder[]>('orders/mine').subscribe((o) => {
      this.orders.set(o);
      this.reasons = {};
    });
  }

  private report(text: string, error: boolean): void {
    this.message.set(text);
    this.isError.set(error);
  }
}

