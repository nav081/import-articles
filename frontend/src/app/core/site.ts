import { Injectable, inject, signal } from '@angular/core';
import { Api } from './api';
import { CompanyInfo } from './models';

@Injectable({ providedIn: 'root' })
export class SiteService {
  private readonly api = inject(Api);
  private requested = false;

  readonly company = signal<CompanyInfo | null>(null);

  load(): void {
    if (this.requested) return;
    this.requested = true;
    this.api.get<CompanyInfo>('site/company').subscribe((c) => this.company.set(c));
  }

  /** Converts rupees to the approximate yuan price shown beside it, or '' until company info loads. */
  cny(inr: number): string {
    const rate = this.company()?.inrPerCny;
    return rate ? '¥' + (inr / rate).toFixed(2) : '';
  }
}
