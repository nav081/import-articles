import { Component, OnInit, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Api, errorMessage } from '../../core/api';
import { PaymentGateway, UpdatePaymentSettingsRequest } from '../../core/models';

interface GatewayForm {
  enabled: boolean;
  publicKey: string;
  secretKey: string;
  environment: 'sandbox' | 'live';
}

@Component({
  selector: 'app-admin-payments',
  imports: [FormsModule, DatePipe],
  template: `
    <h1>Payment gateways</h1>
    <p class="muted">Gateways are off until you enable them and save their keys. Keys are stored in the database and are never shown again in full.</p>

    @if (message()) {
      <div class="alert" [class.alert-error]="isError()" [class.alert-ok]="!isError()">{{ message() }}</div>
    }

    @for (g of gateways(); track g.gateway) {
      <section class="card" style="margin-top: 1rem; max-width: 620px">
        <div class="row" style="justify-content: space-between">
          <h3 style="margin: 0">{{ g.displayName }}</h3>
          @if (g.ready) {
            <span class="badge badge-ok">Live on checkout</span>
          } @else if (g.enabled) {
            <span class="badge badge-warn">Enabled, keys missing</span>
          } @else {
            <span class="badge">Disabled</span>
          }
        </div>
        <p class="muted" style="font-size: .9rem">
          {{ g.supportsInr ? 'INR' : '' }}{{ g.supportsInr && g.supportsUsd ? ' and ' : '' }}{{ g.supportsUsd ? 'USD' : '' }} payments
          @if (g.updatedAt) { · Updated {{ g.updatedAt | date: 'medium' }} }
        </p>

        <form (ngSubmit)="save(g)">

          <label class="row"><input type="checkbox" [name]="g.gateway + '-enabled'" [(ngModel)]="forms[g.gateway].enabled" /> Enabled</label>

          @if (g.gateway !== 'stripe') {
            <div class="field">
              <label [for]="g.gateway + '-pub'">{{ g.gateway === 'razorpay' ? 'Key ID' : 'Client ID' }}</label>
              <input [id]="g.gateway + '-pub'" [name]="g.gateway + '-pub'" [(ngModel)]="forms[g.gateway].publicKey" autocomplete="off" />
            </div>
          }

          <div class="field">
            <label [for]="g.gateway + '-secret'">
              {{ g.gateway === 'stripe' ? 'Secret key' : g.gateway === 'razorpay' ? 'Key secret' : 'Client secret' }}
            </label>
            <input
              [id]="g.gateway + '-secret'"
              [name]="g.gateway + '-secret'"
              type="password"
              autocomplete="new-password"
              [placeholder]="g.hasSecret ? 'Saved ' + g.secretHint + ' (leave blank to keep)' : 'Paste secret key'"
              [(ngModel)]="forms[g.gateway].secretKey" />
          </div>

          @if (g.gateway === 'paypal') {
            <div class="field">
              <label for="paypal-env">Environment</label>
              <select id="paypal-env" name="paypal-env" [(ngModel)]="forms[g.gateway].environment">
                <option value="sandbox">Sandbox (testing)</option>
                <option value="live">Live</option>
              </select>
            </div>
          }

          <button class="btn" type="submit">Save {{ g.displayName }}</button>
        </form>
      </section>
    }
  `,
})
export class AdminPayments implements OnInit {
  private readonly api = inject(Api);

  readonly gateways = signal<PaymentGateway[]>([]);
  readonly message = signal('');
  readonly isError = signal(false);

  forms: Record<string, GatewayForm> = {};

  ngOnInit(): void {
    this.load();
  }

  save(g: PaymentGateway): void {
    const form = this.forms[g.gateway];
    const body: UpdatePaymentSettingsRequest = {
      enabled: form.enabled,
      publicKey: g.gateway === 'stripe' ? null : form.publicKey,
      secretKey: form.secretKey || null,
      environment: g.gateway === 'paypal' ? form.environment : null,
    };
    this.api.put<PaymentGateway>(`admin/payments/${g.gateway}`, body).subscribe({
      next: () => {
        this.report(`${g.displayName} settings saved.`, false);
        this.load();
      },
      error: (err) => this.report(errorMessage(err), true),
    });
  }

  private load(): void {
    this.api.get<PaymentGateway[]>('admin/payments').subscribe((list) => {
      this.gateways.set(list);
      for (const g of list) {
        this.forms[g.gateway] = {
          enabled: g.enabled,
          publicKey: g.publicKey,
          secretKey: '',
          environment: g.environment,
        };
      }
    });
  }

  private report(text: string, error: boolean): void {
    this.message.set(text);
    this.isError.set(error);
  }
}
