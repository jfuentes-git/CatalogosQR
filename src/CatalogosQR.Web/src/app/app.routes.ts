import { Routes } from '@angular/router';
import { authGuard, adminGuard } from './core/auth.guard';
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
import { HelpPage } from './shared/help-page';
import { InventoryPage } from './pages/inventory-page';
import { OrdersPage } from './pages/orders-page';
import { ModulesPage } from './pages/modules-page';
import { AdminModulesPage } from './pages/admin-modules-page';
import { TeamPage } from './pages/team-page';
import { AcceptInvitationPage } from './pages/accept-invitation-page';

export const routes: Routes = [
  { path: '', component: HomePage, pathMatch: 'full' },
  { path: 'login', component: AuthPage, data: { mode: 'login' } },
  { path: 'register', component: AuthPage, data: { mode: 'register' } },
  { path: 'docs', component: HelpPage, data: { mode: 'docs' } },
  { path: 'faq', component: HelpPage, data: { mode: 'faq' } },
  { path: 'support', component: HelpPage, data: { mode: 'support' } },
  { path: 'accept-invitation', component: AcceptInvitationPage },
  { path: 'app', component: AppShell, canActivate: [authGuard], children: [
    { path: '', component: DashboardPage },
    { path: 'catalogs', component: CatalogsPage },
    { path: 'catalogs/:catalogId', component: CatalogEditorPage },
    { path: 'subscription', component: SubscriptionPage },
    { path: 'team', component: TeamPage },
    { path: 'payments-history', component: NoticePage, data: { title: 'Historial de pagos', description: 'Consulta los movimientos y el resultado de tus pagos reportados.' } },
    { path: 'business', component: NoticePage, data: { title: 'Datos del negocio', description: 'Consulta y actualiza la información de tu negocio.' } },
    { path: 'modules', component: ModulesPage },
    { path: 'inventory', component: InventoryPage },
    { path: 'orders', component: OrdersPage },
  ] },
  { path: 'admin', component: AdminShell, canActivate: [adminGuard], children: [
    { path: 'payments', component: AdminPaymentsPage },
    { path: 'subscriptions', component: AdminSubscriptionsPage },
    { path: 'modules', component: AdminModulesPage },
    { path: 'customers', component: NoticePage, data: { title: 'Clientes', description: 'La API actual no expone una ruta para listar los clientes de la plataforma.' } },
    { path: 'businesses', component: NoticePage, data: { title: 'Negocios', description: 'La API actual no expone una ruta administrativa de consulta de negocios.' } },
    { path: 'payments-history', component: NoticePage, data: { title: 'Pagos', description: 'La API actual permite consultar transferencias pendientes de revisión, pero no ofrece un historial de todos los pagos.' } },
  ] },
  { path: ':slug', component: PublicCatalogPage },
  { path: '**', redirectTo: '' },
];
