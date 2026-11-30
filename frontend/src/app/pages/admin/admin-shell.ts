import { Component, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from '../../core/auth';
import { Perm } from '../../core/models';

@Component({
  selector: 'app-admin-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  template: `
    <div class="admin">
      <nav class="side">
        <div class="side-title">Admin</div>
        <a routerLink="/admin/dashboard" routerLinkActive="active">Dashboard</a>
        @if (auth.has(perm.articlesWrite)) {
          <a routerLink="/admin/articles" routerLinkActive="active">Articles</a>
        }
        @if (auth.has(perm.categoriesManage)) {
          <a routerLink="/admin/catalog" routerLinkActive="active">Categories</a>
        }
        @if (auth.has(perm.landedCostManage)) {
          <a routerLink="/admin/landed-cost" routerLinkActive="active">Landed-cost rates</a>
        }
        @if (auth.has(perm.ordersViewAll)) {
          <a routerLink="/admin/orders" routerLinkActive="active">Orders</a>
        }
        @if (auth.has(perm.usersManage)) {
          <a routerLink="/admin/users" routerLinkActive="active">Members</a>
        }
        @if (auth.has(perm.rolesManage)) {
          <a routerLink="/admin/roles" routerLinkActive="active">Roles</a>
        }
        @if (auth.has(perm.paymentsManage)) {
          <a routerLink="/admin/payments" routerLinkActive="active">Payments</a>
        }
        @if (auth.has(perm.emailManage)) {
          <a routerLink="/admin/email" routerLinkActive="active">Email</a>
        }
        @if (auth.has(perm.auditView)) {
          <a routerLink="/admin/audit" routerLinkActive="active">Audit log</a>
        }
        <a routerLink="/" class="back">← Back to store</a>
      </nav>
      <section>
        <router-outlet />
      </section>
    </div>
  `,
})
export class AdminShell {
  protected readonly auth = inject(AuthService);
  protected readonly perm = Perm;
}
