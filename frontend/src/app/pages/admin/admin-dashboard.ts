import { Component, OnInit, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { Api } from '../../core/api';
import { Dashboard } from '../../core/models';

@Component({
  selector: 'app-admin-dashboard',
  imports: [DecimalPipe, RouterLink],
  template: `
    <div class="page-head">
      <h1>Dashboard</h1>
      <div class="row">
        <a class="btn btn-ghost btn-sm" routerLink="/admin/articles/new">New item</a>
        <a class="btn btn-ghost btn-sm" routerLink="/admin/orders">View orders</a>
      </div>
    </div>
    @if (stats(); as s) {
      <div class="grid">
        <div class="card stat-card"><span class="label">Published articles</span><span class="stat">{{ s.publishedArticles }}</span></div>
        <div class="card stat-card"><span class="label">In review</span><span class="stat">{{ s.articlesInReview }}</span></div>
        <div class="card stat-card"><span class="label">Drafts</span><span class="stat">{{ s.drafts }}</span></div>
        <div class="card stat-card"><span class="label">Members</span><span class="stat">{{ s.members }}</span></div>
        <div class="card stat-card"><span class="label">Paid orders</span><span class="stat">{{ s.paidOrders }}</span></div>
        <div class="card stat-card"><span class="label">Revenue (all currencies, unconverted)</span><span class="stat">{{ s.revenue | number: '1.0-2' }}</span></div>
      </div>
    } @else {
      <p class="muted">Loading…</p>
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
