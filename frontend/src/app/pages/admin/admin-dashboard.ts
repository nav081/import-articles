import { Component, OnInit, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { Api } from '../../core/api';
import { Dashboard } from '../../core/models';

@Component({
  selector: 'app-admin-dashboard',
  imports: [DecimalPipe],
  template: `
    <h1>Dashboard</h1>
    @if (stats(); as s) {
      <div class="grid">
        <div class="card"><div class="muted">Published articles</div><div class="stat">{{ s.publishedArticles }}</div></div>
        <div class="card"><div class="muted">In review</div><div class="stat">{{ s.articlesInReview }}</div></div>
        <div class="card"><div class="muted">Drafts</div><div class="stat">{{ s.drafts }}</div></div>
        <div class="card"><div class="muted">Members</div><div class="stat">{{ s.members }}</div></div>
        <div class="card"><div class="muted">Paid orders</div><div class="stat">{{ s.paidOrders }}</div></div>
        <div class="card"><div class="muted">Revenue (all currencies, unconverted)</div><div class="stat">{{ s.revenue | number: '1.0-2' }}</div></div>
      </div>
    }
  `,
})
export class AdminDashboard implements OnInit {
  private readonly api = inject(Api);
  readonly stats = signal<Dashboard | null>(null);

  ngOnInit(): void {
    this.api.get<Dashboard>('admin/dashboard').subscribe((d) => this.stats.set(d));
  }
}
