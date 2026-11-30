import { Routes } from '@angular/router';
import { authGuard, permissionGuard } from './core/guards';
import { Perm } from './core/models';

export const routes: Routes = [
  { path: '', loadComponent: () => import('./pages/home').then((m) => m.Home) },
  { path: 'articles', loadComponent: () => import('./pages/articles').then((m) => m.Articles) },
  { path: 'articles/:slug', loadComponent: () => import('./pages/article-detail').then((m) => m.ArticleDetail) },
  { path: 'products/:slug', redirectTo: 'articles/:slug' },
  { path: 'sitemap', loadComponent: () => import('./pages/sitemap-page').then((m) => m.SitemapPage) },
  { path: 'checkout/return', loadComponent: () => import('./pages/checkout-result').then((m) => m.CheckoutResult) },
  { path: 'checkout/cancel', data: { cancelled: true }, loadComponent: () => import('./pages/checkout-result').then((m) => m.CheckoutResult) },
  { path: 'login', loadComponent: () => import('./pages/login').then((m) => m.Login) },
  { path: 'account', canActivate: [authGuard], loadComponent: () => import('./pages/account').then((m) => m.Account) },
  { path: 'account/orders', canActivate: [authGuard], loadComponent: () => import('./pages/account-orders').then((m) => m.AccountOrders) },
  { path: 'account/addresses', canActivate: [authGuard], loadComponent: () => import('./pages/account-addresses').then((m) => m.AccountAddresses) },
  {
    path: 'admin',
    canActivate: [permissionGuard(Perm.adminAccess)],
    loadComponent: () => import('./pages/admin/admin-shell').then((m) => m.AdminShell),
    children: [
      { path: '', redirectTo: 'dashboard', pathMatch: 'full' },
      { path: 'dashboard', loadComponent: () => import('./pages/admin/admin-dashboard').then((m) => m.AdminDashboard) },
      { path: 'articles', canActivate: [permissionGuard(Perm.articlesWrite)], loadComponent: () => import('./pages/admin/admin-articles').then((m) => m.AdminArticles) },
      { path: 'articles/new', canActivate: [permissionGuard(Perm.articlesWrite)], loadComponent: () => import('./pages/admin/admin-article-edit').then((m) => m.AdminArticleEdit) },
      { path: 'articles/:id', canActivate: [permissionGuard(Perm.articlesWrite)], loadComponent: () => import('./pages/admin/admin-article-edit').then((m) => m.AdminArticleEdit) },
      { path: 'catalog', loadComponent: () => import('./pages/admin/admin-catalog').then((m) => m.AdminCatalog) },
      { path: 'products', redirectTo: 'articles', pathMatch: 'full' },
      { path: 'products/new', redirectTo: 'articles/new', pathMatch: 'full' },
      { path: 'products/:id', redirectTo: 'articles/:id' },
      { path: 'landed-cost', canActivate: [permissionGuard(Perm.landedCostManage)], loadComponent: () => import('./pages/admin/admin-landed-cost').then((m) => m.AdminLandedCost) },
      { path: 'orders', canActivate: [permissionGuard(Perm.ordersViewAll)], loadComponent: () => import('./pages/admin/admin-orders').then((m) => m.AdminOrders) },
      { path: 'users', canActivate: [permissionGuard(Perm.usersManage)], loadComponent: () => import('./pages/admin/admin-users').then((m) => m.AdminUsers) },
      { path: 'roles', canActivate: [permissionGuard(Perm.rolesManage)], loadComponent: () => import('./pages/admin/admin-roles').then((m) => m.AdminRoles) },
      { path: 'payments', canActivate: [permissionGuard(Perm.paymentsManage)], loadComponent: () => import('./pages/admin/admin-payments').then((m) => m.AdminPayments) },
    ],
  },
  { path: '**', redirectTo: '' },
];
