import { Routes } from '@angular/router';
import { authGuard, adminGuard, ownerGuard, moduleGuard } from './core/auth.guard';
import { HomePage } from './pages/home-page';
import { AuthPage } from './pages/auth-page';
import { AppShell } from './shell/app-shell';
import { AdminShell } from './shell/admin-shell';
import { DashboardPage } from './pages/dashboard-page';
import { CatalogsPage } from './pages/catalogs-page';
import { CatalogEditorPage } from './pages/catalog-editor-page';
import { SubscriptionPage } from './pages/subscription-page';
import { PublicCatalogPage } from './pages/public-catalog-page';
import { AdminPaymentsPage } from './pages/admin-payments-page';
import { AdminSubscriptionsPage } from './pages/admin-subscriptions-page';
import { NoticePage } from './shared/notice-page';
import { InventoryPage } from './pages/inventory-page';
import { ModulesPage } from './pages/modules-page';
import { AdminModulesPage } from './pages/admin-modules-page';
import { TeamPage } from './pages/team-page';
import { AcceptInvitationPage } from './pages/accept-invitation-page';
import { PaymentsHistoryPage } from './pages/payments-history-page';
import { ProfilePage } from './pages/profile-page';

export const routes: Routes = [
  { path: '', component: HomePage, pathMatch: 'full' },
  { path: 'login', component: AuthPage, data: { mode: 'login' } },
  { path: 'register', component: AuthPage, data: { mode: 'register' } },
  { path: 'forgot-password', component: AuthPage, data: { mode: 'forgot-password' } },
  { path: 'reset-password', component: AuthPage, data: { mode: 'reset-password' } },
  { path: 'docs', loadComponent: () => import('./shared/help-page').then(m => m.HelpPage), data: { mode: 'docs' } },
  { path: 'docs/:articleId', loadComponent: () => import('./shared/help-page').then(m => m.HelpPage), data: { mode: 'docs' } },
  { path: 'faq', loadComponent: () => import('./shared/help-page').then(m => m.HelpPage), data: { mode: 'faq' } },
  { path: 'support', loadComponent: () => import('./shared/help-page').then(m => m.HelpPage), data: { mode: 'support' } },
  { path: 'accept-invitation', component: AcceptInvitationPage },
  { path: 'app', component: AppShell, canActivate: [authGuard], children: [
    { path: '', component: DashboardPage },
    { path: 'dashboard', loadComponent: () => import('./pages/bi-dashboard-page').then(m => m.BiDashboardPage), canActivate: [moduleGuard('DASHBOARD')] },
    { path: 'profile', component: ProfilePage },
    { path: 'catalogs', component: CatalogsPage, canActivate: [moduleGuard('CATALOGS')] },
    { path: 'catalogs/:catalogId', component: CatalogEditorPage, canActivate: [moduleGuard('CATALOGS')] },
    { path: 'products', loadComponent: () => import('./pages/products-page').then(m => m.ProductsPage), canActivate: [moduleGuard('CATALOGS')] },
    { path: 'subscription', component: SubscriptionPage, canActivate: [ownerGuard] },
    { path: 'team', component: TeamPage, canActivate: [ownerGuard] },
    { path: 'payments-history', component: PaymentsHistoryPage, canActivate: [ownerGuard] },
    { path: 'business', loadComponent: () => import('./pages/business-page').then(m => m.BusinessPage), canActivate: [ownerGuard] },
    { path: 'modules', component: ModulesPage, canActivate: [ownerGuard] },
    { path: 'inventory', component: InventoryPage, canActivate: [moduleGuard('INVENTORY')] },
    { path: 'orders', loadComponent: () => import('./pages/orders-page').then(m => m.OrdersPage), canActivate: [moduleGuard('ORDERS')] },
    { path: 'customers', loadComponent: () => import('./pages/customers-page').then(m => m.CustomersPage), canActivate: [moduleGuard('CUSTOMERS')] },
    { path: 'cashier', loadComponent: () => import('./pages/cashier-page').then(m => m.CashierPage), canActivate: [moduleGuard('CASHIER')] },
  ] },
  { path: 'admin', component: AdminShell, canActivate: [adminGuard], children: [
    { path: 'payments', component: AdminPaymentsPage },
    { path: 'subscriptions', component: AdminSubscriptionsPage },
    { path: 'modules', component: AdminModulesPage },
    { path: 'customers', loadComponent: () => import('./pages/admin-platform-directory-page').then(m => m.AdminPlatformDirectoryPage), data: { section: 'customers' } },
    { path: 'businesses', loadComponent: () => import('./pages/admin-platform-directory-page').then(m => m.AdminPlatformDirectoryPage), data: { section: 'businesses' } },
    { path: 'payments-history', loadComponent: () => import('./pages/admin-platform-directory-page').then(m => m.AdminPlatformDirectoryPage), data: { section: 'payments' } },
  ] },
  {
    path: 'payment/:status',
    redirectTo: (route) => {
      const s = route.params['status'] ?? 'success';
      return `/app/subscription?status=${encodeURIComponent(s)}`;
    }
  },
  { path: 'payment', redirectTo: 'app/subscription' },
  { path: 'subscription', redirectTo: 'app/subscription' },
  { path: ':slug', component: PublicCatalogPage },
  { path: '**', redirectTo: '' },
];
