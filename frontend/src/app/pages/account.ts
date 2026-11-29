import { Component, OnInit, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { Api } from '../core/api';
import { AuthService } from '../core/auth';
import { Order } from '../core/models';

@Component({
  selector: 'app-account',
  imports: [RouterLink, DatePipe],
  template: `
    <h1>My account</h1>
    @if (auth.user(); as u) {
      <p class="muted">{{ u.displayName }} · {{ u.email }}</p>
    }

    <h2>Purchases</h2>
    @if (orders().length) {
      <table>
        <thead>
          <tr><th>Item</th><th>Amount</th><th>Gateway</th><th>Status</th><th>Date</th></tr>
        </thead>
        <tbody>
          @for (o of orders(); track o.id) {
            <tr>
              <td>{{ o.articleTitle }} × {{ o.quantity }}</td>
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
    } @else {
      <p class="muted">No purchases yet. <a routerLink="/">Browse products</a></p>
    }
  `,
})
export class Account implements OnInit {
  protected readonly auth = inject(AuthService);
  private readonly api = inject(Api);
  readonly orders = signal<Order[]>([]);

  ngOnInit(): void {
    this.api.get<Order[]>('orders/mine').subscribe((o) => this.orders.set(o));
  }
}
