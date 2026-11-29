import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api, errorMessage } from '../../core/api';
import { LandedCostSettings } from '../../core/models';

@Component({
  selector: 'app-admin-landed-cost',
  imports: [FormsModule],
  template: `
    <h1>Landed-cost rates</h1>
    <p class="muted">These rates drive the landed-cost breakdown on every product page. Confirm them with IFC before publishing.</p>

    @if (message()) {
      <div class="alert" [class.alert-error]="isError()" [class.alert-ok]="!isError()">{{ message() }}</div>
    }

    @if (settings(); as s) {
      <form (ngSubmit)="save(s)" class="rates-form">
        <div class="field"><label for="fx">INR per CNY</label><input id="fx" name="fx" type="number" min="0" step="0.01" [(ngModel)]="s.inrPerCny" /></div>
        <div class="field"><label for="bcd">Basic duty (%)</label><input id="bcd" name="bcd" type="number" min="0" step="0.01" [(ngModel)]="s.basicDutyPercent" /></div>
        <div class="field"><label for="sws">SWS (% of basic duty)</label><input id="sws" name="sws" type="number" min="0" step="0.01" [(ngModel)]="s.swsPercentOfBasicDuty" /></div>
        <div class="field"><label for="igst">IGST (%)</label><input id="igst" name="igst" type="number" min="0" step="0.01" [(ngModel)]="s.igstPercent" /></div>
        <div class="field"><label for="ins">Insurance (% of invoice)</label><input id="ins" name="ins" type="number" min="0" step="0.001" [(ngModel)]="s.insurancePercent" /></div>
        <div class="field"><label for="fixed">Fixed order cost (₹ per order)</label><input id="fixed" name="fixed" type="number" min="0" step="1" [(ngModel)]="s.fixedOrderCostInr" /></div>
        <div class="field"><label for="air">Air freight (₹ per kg)</label><input id="air" name="air" type="number" min="0" step="0.01" [(ngModel)]="s.airRatePerKgInr" /></div>
        <div class="field"><label for="sea">Sea freight (₹ per CBM)</label><input id="sea" name="sea" type="number" min="0" step="0.01" [(ngModel)]="s.seaRatePerCbmInr" /></div>
        <button class="btn" type="submit" [disabled]="busy()">Save rates</button>
      </form>
    }
  `,
  styles: [`.rates-form { max-width: 480px; }`],
})
export class AdminLandedCost implements OnInit {
  private readonly api = inject(Api);

  readonly settings = signal<LandedCostSettings | null>(null);
  readonly message = signal('');
  readonly isError = signal(false);
  readonly busy = signal(false);

  ngOnInit(): void {
    this.api.get<LandedCostSettings>('admin/landed-cost').subscribe({
      next: (s) => this.settings.set(s),
      error: (err) => this.report(errorMessage(err), true),
    });
  }

  save(s: LandedCostSettings): void {
    this.busy.set(true);
    this.api.put<LandedCostSettings>('admin/landed-cost', s).subscribe({
      next: (saved) => {
        this.busy.set(false);
        this.settings.set(saved);
        this.report('Rates saved.', false);
      },
      error: (err) => {
        this.busy.set(false);
        this.report(errorMessage(err), true);
      },
    });
  }

  private report(text: string, error: boolean): void {
    this.message.set(text);
    this.isError.set(error);
  }
}
